# M7 Windows x64 validation, 2026-12-24 local time

**Unsigned managed candidate. Performance and broader platform acceptance remain open.**
Branch `codex/m7-windows` was created at verified `cb07bffb6a0212dcdfc653a1d12af9551b8832a9` in a separate worktree. Candidate source is `0e0efde3427fd6e7901e189dc46f04e304c5ca94`. UTC runs span December 24–25. No Linux networking, central coverage ledger, common content selection or shared CI changes. Earlier [M2](m2-windows-2026-11-20.md), [storage](m2-windows-storage-fix-2026-11-20.md) and [M6](../m6.md) observations retain their own revisions. No original executable, private capture, protected HOT interchange, signing or publication was used.

## Machine and artifacts

Windows 11 Pro 10.0.26300, x64, Intel Core i5-14500 (14 cores, 20 logical), 68,372,914,176 bytes RAM, UHD Graphics 770 driver 32.0.101.7092, 1920×1080, observed scale 1. Visual Studio 2026 Community Developer PowerShell 18.10.2, x64 host/target, tools 14.51.36231, cl 19.51.36260. Git for Windows 2.55.0.windows.5, Python 3.14.7 with SQLite 3.50.4. Pinned .NET SDK 11.0.101, framework-dependent runtime 11.0.1, packaged CoreCLR and Native AOT packs 11.0.0. MSYS GNU make 4.4.1-3 from the official MSYS2 x86_64 repository (archive SHA-256 `af0bdba17f06fe037f0194069adaa31a8fe45f1a11381501896aea1fae37bd5d`) and Git Bash were build tools only.

Local outputs under ignored `build/` in the Windows worktree. Keep the sidecar .sha256 files. Intermediate ZIPs are superseded.

| Path relative to build | SHA-256 | Scope |
| --- | --- | --- |
| m7-windows/OpenCiv2.Desktop-win-x64.zip | `0cdb8ecf9d92a5107e644ccede2961e25d1d6c7d5c466a855caae862055b7765` | 342,612,449 bytes, managed, 420 manifest entries |
| packages/oc2-win-x64.zip | `766c17ce3ad50b85072b65a24dfbe6ede2022db6fbf95dc01c51d157b35f7d8f` | Base revision |
| packages/oc2-sqlite-win-x64.zip | `0284bf832cc859070df75503decc10adf9d13b1e2b4706d50458c30898e96621` | Base revision, MSVC SQLite 3.54.1 |
| x02.json | `2f3dfc775745fe2de6c5718bde565de111baeb56ddb76cbe0f1b5433630c8cf5` | Base revision, native adapter |
| aot/OpenCiv2.Desktop.exe | `ec20b4c66d5f087a4b041c334647754beabb3ed6c4aac2a58f29d1d4092bfff5` | Diagnostic build, keep adjacent files |

## Baseline and corrections

* Locked Release root and App builds passed without warnings. At the base, 4,080 core cases ran in 392 s. **4,062 passed, eight failed, ten skipped**. The repaired Release assembly ran separately from `build/focused`, with **4,071 passed, zero failed, ten skipped** out of 4,081 in 478 s. The focused subset passed all 110. See `core-test.log`, `core2.log` and `filter.log`. An overlapping rebuild first hit Windows file locks in the default output. Running the test DLL directly also rejected the filter syntax. The isolated output and Microsoft.Testing.Platform runner resolved these harness errors.
* Two ClassicTextCaptureTests (relative context and restored fallback), NativeClassicTests (turn rotation) and ClassicAssetImportFileTests (selected paths) exposed extended Windows prefixes in working-directory identities. Keep canonical mount checks and normalize ordinary replay working paths. NativeUnitSoundFileTests, NativeRuleFileTests and NativeEventFileTests failed replacement with held readers. Reuse the Windows byte-store publication strategy, retire an existing backup before replacement and restore it on rejected publication. Denied delete-sharing now has a regression that checks both files and staging. ClassicGameplayResourcesTests assumed that native slashes yield a third spelling for the WAV size cap. The corrected fixture uses a distinct mixed-case alias on all hosts.
* Ten default skips comprise eight gated NativeVideoTests (four format/audio combinations, fractional sample boundaries, cancellation and invalid input, pacing without audio, and replacement), NativeVorbisTests' synthetic stereo fixture and NativeAudioTests' live output case. The separate Windows video run below exercises all eight. No isolated device sink or independent libvorbis encoder was supplied.
* X02 passed 50 controlled and seven PCG32 vectors, seven adapter checks, eight script checks and four session checks. Five SQLite managed tests passed. Extracted base had 41 passes, zero failures and two skips out of 43. SQLite had 47 passes, zero failures and the same two skips out of 49. WinError 1314 prevented creating links for the outside-mount and nested-gameplay escape fixtures. Base rejected SQLite export. The Windows private-console test cancelled during staging with exit 130, unchanged input and no output or temporary residue. Closed stdout returned 2 with a complete database passing integrity_check.
* Root, App and SQLite format and verification passed. Boundary check covered 44 projects, coverage metadata 452 families and 3,334 shared groups. Registry validation passed. Identity (9), publish notice (13), video builder (4) and Windows package (2) tests all passed.
* The clean candidate reran the Release root build and all 57+7+8+4 X02 checks. `post-x02.json` SHA-256 is `28d0f6183fea3bd5b0f613018438fdcfd6a0e35d052202390adff7b200b8f153`. The full core rerun predates the later desktop-only work. Neither CLI ZIP was relabelled as the final desktop revision.

## Managed installation

The packager reuses the ordinary project lock graphs with an empty win-x64 target in temporary lock copies. It performs locked restore, self-contained publication with the pinned runtime verified by the notice collector, approved graphics selection, manifest verification and ZIP creation via the existing CLI helpers. The first optional-dependency check also rejected Avalonia.Win32.Automation.dll. The corrected test retains accessibility while rejecting Lua, OpenCiv2 automation and SQLite. The package includes START-HERE.txt, license, a 28-package inventory with 42 notice files, miniaudio, the restricted FFmpeg pair and source, the 2026.11.08.1 atlas, DejaVu 2.37 faces and 91 pinned media entries. The extracted candidate passed verify_package and verified_graphics (20 inputs including the asset manifest).

* The new Windows ZIP opened via Explorer under `%TEMP%\M7 Windows café 東京 03\OpenCiv2.Desktop-win-x64` and reported Full graphics. No prior OpenCiv2 application storage was present. Default saves go under `%APPDATA%\OpenCiv2\storage`. The OS account itself was existing and the picker retained Windows history. No new Windows login or physically SDK-free machine was used. For play we used new storage directories, system-only PATH, empty runtime roots and the extraction parent as working directory. DOTNET_HOST_TRACE located coreclr.dll inside the ZIP tree. The .NET SDK and system .NET install are unnecessary for this self-contained build on the tested OS. Other Windows versions and clean VM prerequisites are unqualified.
* The first media-enabled extraction (`win-final`, SHA-256 `c1441017792d34cd0656951eb27655bf85dbe16218f4357f971b2f547705b913`, before AOT changes) entered new-game setup as Caesar, reached orders, opened Ctrl+S, cancelled the Windows folder picker with Escape, returned to the destination field, saved on the first click and exited via Ctrl+Shift+Q. Cold load and Ctrl+G persisted options. Alt+Enter filled the actual 1920×1080 screen without title bar or taskbar and restored the previous window. A two-human handoff reached Babylonian orders. Intermediate packages are excluded from release selection.
* On the final normalized ZIP, a new process loaded that native save, showed Rome's turn 1, 4000 BC, 50 gold, Settlers (84,64), saved with Ctrl+S and Enter to `scope/Single-ca_b4000.oc2save`, then quit with confirmation. A cold process with another profile reopened that file with the same turn, treasury and unit and accepted Ctrl+G with “Options saved”. A fresh two-seat game through Hotseat → Start a New Game reached Roman orders (61,57), hid the map on End turn, prompted for Hammurabi and reached Babylonian orders (82,54). No HOT file or password exchange. The seven final MapProbe invocations passed, including 280 bundled startup assertions, 138 cold resume assertions, hotseat owner and files, single-player files, bindings and 280 exact CPU retained/fresh frame comparisons. Earlier bundled startup failed on the production save destination before the working-directory fix.
* Accessibility exposed named setup rows, fields, modal controls and handoff text. The UI Automation tree was intermittently unavailable on the active map. Two automated Quit clicks on the final title left the window open. The captured pointer after the first landed about 30 pixels below the targeted label. Alt+F4 closed it. On the AOT Riverbend probe an element-index click similarly landed below Send. Direct window-relative pointer clicks after cancellation and confirmation worked. This does not prove the cause of [the M2 misses](m2-windows-2026-11-20.md). Keep pointer reliability open. Physical mouse, IME, screen reader, mixed monitor scaling, alternate displays, device interruption and listening remain unverified. No Firefox installation or cached Firefox browser was found, so Firefox smoke and storage were skipped. No browser portability claim.

## Media and Native AOT

The first Windows media and music probes failed with missing ffprobe and media UI failed “wonder renders while playing”. MSVC built the hash-pinned 8.0.4 source with the Linux provider's restricted options plus MSVC/x86_64/win64. The packaging helper checks configuration, LGPL 2.1, file/pipe only, AVI/Ogg input, rawvideo/f32le output and Windows DLL imports via dumpbin. ffmpeg.exe used bcrypt, PSAPI, SHELL32 and KERNEL32. ffprobe.exe used the same list except PSAPI. Source, both builders, license, rebuild instructions, tool details and hashes are in video/. No system FFmpeg lookup. Final missing media root returned 2 and named the missing LICENSE-media. A damaged installation needs re-extraction.

The provider rerun passed the three probes, including decoding 89 tracks (longest 272 s), playing 165 Pyramids and 180 Russian herald frames, range and cancellation checks and 50 music checks. Audio here was silent. Pinned miniaudio 0.11.26 passed 400 exact offline PCM/loop/replacement checks using a separate test-only DLL. NativeVideoTests passed 9/9 with the production pair and a separate test-only AVI encoder built from the same pinned release. This tests software interruption and failure recovery, not the speaker or mixer. The encoder was excluded from the ZIP. Keep [content gaps](../content/free-media.md) separate.

The initial win-x64 AOT locked restore failed NU1004. The Windows lock lacked the existing Platform.Native → Network project edge. No external version/hash changed. Eight IL2026/IL3050 errors in graphics and artwork settings required generated JSON metadata. The next compile found ten more in power history and anonymous diagnostic snapshots. Generated power history metadata and explicitly limiting setup/single-player observation to managed hosts allowed publication without suppressions. AOT Riverbend observation remained available. **Two ILC diagnostics remain** for Avalonia.Win32 DComposition DesktopDevice and Device VTable CreateTargetForHwnd. UnmanagedCallersOnly callbacks contain a non-blittable bool and will throw if invoked. Startup cannot establish safety. Leave AOT opt-in pending an upstream fix or validated composition constraint.

The separate AOT Riverbend preview saw only slots 0–2, scale 1 and dynamicCodeSupported false. Cancel and Decline each committed zero effects. Enter confirmed one change, repetition completed unchanged with zero effects. Three observation publication retries appeared during concurrent reads. Later states were received and Alt+F4 closed the window. This probe used preview art, not the managed installation. No GPU promotion.

## Performance on this host

Explorer double-click to first observed title window took approximately 1.81 s on the candidate (2.58 s on the earlier media-enabled ZIP). These single samples include automation overhead. They do not measure first presented game frame. CPU offscreen MapProbe ran before the last desktop edits, with DOTNET_PROCESSOR_COUNT=8 and concurrent build/format work. This is a loaded-machine sample. Three runs at each size checked 300 changing frames or 20 cold frames per run, all equal. Cold admission separately took 296.65 ms for atlas and 10.24 ms for fonts. The [budgets](../performance/map-rendering.md) remain unchanged.

| Backing size and scale | Dirty p95 ms | Dirty p99 ms | Cold p95 ms |
| --- | --- | --- | --- |
| 1920×1080, 1× | 13.74 / 10.30 / 17.30 | 16.41 / 13.54 / 23.68 | 544.27 / 155.62 / 144.82 |
| 3840×2160, 1× | 25.63 / 32.07 / 33.26 | 32.38 / 34.59 / 37.54 | 315.73 / 541.92 / 366.50 |
| 5120×2880, 2× | 41.67 / 45.48 / 44.21 | 48.65 / 48.71 / 52.16 | 363.74 / 734.99 / 299.85 |

**Failed timing gates.** Seven of nine dirty runs exceeded p95 16.7 ms, five exceeded p99 33.3 ms and seven cold runs exceeded p95 250 ms. Repeat on an idle machine with presentation timing before any platform claim. Offscreen backing sizes are independent of physical monitor evidence. Local raw reports are `perf-dirty-world.json` (`965940d3a22256836053f5298cd83519d1231bae2fae5eb46f0adf5ccbbc4b72`) and `perf-cold-full.json` (`3cfea6b3938d9da5ee5b955e5ce44b26646a7e669daa913ac9993c8d3282ca80`).

## Reproduction

From a clean worktree use x64 Developer PowerShell. Put the SDK from global.json and Python on PATH and set DOTNET_ROOT. Use local writable caches, separate profiles and fresh destinations. For the CLI baseline run the following at the base revision, then repeat the managed checks at the candidate. The signal helper was added on this branch. Do not run competing restores against the same obj directory.

```powershell
$env:DOTNET_CLI_HOME="$PWD/build/home"
$env:PYTHONUTF8=1
dotnet --version
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore
$a='tests/OpenCiv2.ConformanceAdapter/bin/Release/net11.0/OpenCiv2.ConformanceAdapter.dll'
python tools/dotnet/pcg_fixtures.py
python tools/dotnet/run_conformance.py --report build/x02.json --adapter dotnet $a
python tools/dotnet/test_conformance.py --adapter dotnet $a
python tests/conformance_script_adapter.py dotnet $a
python tests/conformance_session_adapter.py dotnet $a
python tools/dotnet/build_sqlite.py
python tools/dotnet/package_cli.py
python tools/dotnet/package_cli.py --sqlite
python tools/dotnet/test_package.py build/packages/oc2-win-x64.zip --report build/base.json
python tools/dotnet/test_package.py build/packages/oc2-sqlite-win-x64.zip --report build/sqlite.json
python -m zipfile -e build/packages/oc2-sqlite-win-x64.zip build/sqlite-extracted
python tools/dotnet/test_sqlite_windows.py build/sqlite-extracted/oc2-sqlite-win-x64/oc2-sqlite.exe
dotnet restore solutions/OpenCiv2.Sqlite.slnx --locked-mode
dotnet test --project tests/OpenCiv2.Sqlite.Tests -c Release --no-restore
```

Put Git Bash and MSYS make on PATH ahead of any WSL shim, with MSVC available. The MSYS make executable was unpacked locally. Use approved asset and font roots as in [BUILDING](../BUILDING.md). The run used locally cached, hash-checked archives with --archive and an offline pinned media directory with --source. For FFmpeg the configure and make commands in the supplied rebuild file were run directly, then build_video_windows.stage collected those outputs. The wrapper combines these steps. The final receipt uses Git LF builder bytes. Rebuild after changing a builder.

```powershell
python tools/dotnet/build_audio.py
python tools/dotnet/build_audio.py --test --output build/audio-test
python tools/dotnet/test_audio_native.py build/audio-test/oc2_audio.dll build/audio-test.json
python tools/stage_media.py
python tools/dotnet/stage_browser_content.py --bundle build/desktop --assets $env:ASSETS --fonts $env:FONTS
python tools/dotnet/build_video_windows.py
python tools/dotnet/build_video_windows.py --verify
python tools/dotnet/package_desktop_windows.py --output build/m7-windows
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
dotnet build solutions/OpenCiv2.App.slnx -c Release --no-restore
$map='tests/OpenCiv2.MapProbe/bin/Release/net11.0'
$probe="$map/OpenCiv2.MapProbe.dll"
$assets='build/desktop/content/assets'
$fonts='build/desktop/content/fonts'
foreach ($mode in 'startup','resume') {
    dotnet $probe $assets $fonts build/recheck-bundled "--bundled-$mode-checks"
}
foreach ($mode in 'desktop-binding','single-player-file','hotseat-owner','hotseat-file','presentation') {
    dotnet $probe $assets $fonts "build/recheck-$mode" "--$mode-checks"
}
New-Item -ItemType Directory -Force "$map/video"
Copy-Item build/video/windows/*.exe "$map/video/"
dotnet $probe --media-checks build/media/runtime build/media-2.json
dotnet $probe --media-ui-checks build/media/runtime build/media-ui-2.json
dotnet $probe $assets $fonts build/music-ui-2.json --music-ui-checks
$env:DOTNET_PROCESSOR_COUNT=8
foreach ($mode in 'dirty-world','cold-full') {
    dotnet $probe $assets $fonts "build/perf-$mode.json" --performance $mode
}
dotnet restore src/OpenCiv2.Desktop --artifacts-path build/aot-temp -p:Oc2DesktopAot=true --locked-mode
dotnet publish src/OpenCiv2.Desktop --artifacts-path build/aot-temp -c Release -p:Oc2DesktopAot=true --no-restore -o build/aot
build/aot/OpenCiv2.Desktop.exe --game riverbend --storage-directory build/aot-profile --observe build/aot-view.json
```

For the **test encoder only**, use a second fresh extraction of the same pinned FFmpeg source. Run the following in Git Bash in that source directory. Never stage this build in the package.

```sh
./configure --toolchain=msvc --arch=x86_64 --target-os=win64 --disable-autodetect --disable-network --disable-doc --disable-debug --disable-x86asm --disable-shared --enable-static --disable-gpl --disable-nonfree --disable-version3 --disable-programs --enable-ffmpeg --disable-everything --enable-decoder=rawvideo,pcm_f32le --enable-demuxer=rawvideo,pcm_f32le --enable-muxer=avi --enable-encoder=rawvideo,cinepak,pcm_s16le --enable-protocol=file,pipe --enable-filter=format,aformat,scale,aresample,null,anull
make -j8 ffmpeg.exe
```

```powershell
dotnet build tests/OpenCiv2.Base.Tests -c Release --no-restore -o build/focused
$env:OC2_TEST_NATIVE_VIDEO=1
$env:OC2_TEST_FFMPEG="$PWD/build/video/windows/ffmpeg.exe"
$env:OC2_TEST_FFPROBE="$PWD/build/video/windows/ffprobe.exe"
$env:OC2_TEST_VIDEO_FIXTURE_FFMPEG="$PWD/build/test-encoder/ffmpeg-8.0.4/ffmpeg.exe"
dotnet test --test-modules build/focused/OpenCiv2.Base.Tests.dll -- --filter-class '*NativeVideoTests'
```

Extract the desktop ZIP outside the source tree. For the default smoke test double-click OpenCiv2.Desktop.exe in Explorer. For an isolated run use a fresh shell in the extraction parent. Before removing the SDK from PATH, compare Get-FileHash with the sidecar and check the extracted inventory from the repository root in that shell.

```powershell
$extract=Join-Path $env:TEMP 'M7 Windows café 東京 03'
$zip='build/m7-windows/OpenCiv2.Desktop-win-x64.zip'
if ((Get-FileHash $zip).Hash -ne (Get-Content "$zip.sha256").Split(' ')[0]) { throw 'Checksum mismatch' }
python -m zipfile -e $zip $extract
python -c "import sys;sys.path.insert(0,'tools/dotnet');from package_cli import verify_package,Path;from stage_browser_content import verified_graphics;d=Path(sys.argv[1]);print(len(verify_package(d)['files']),len(verified_graphics(d/'content/assets',d/'content/fonts')))" "$extract/OpenCiv2.Desktop-win-x64"
Set-Location $extract
$env:DOTNET_ROOT="$extract/empty"
$env:DOTNET_ROOT_X64=$env:DOTNET_ROOT
New-Item -ItemType Directory -Force $env:DOTNET_ROOT
$env:PATH="$env:SystemRoot/system32;$env:SystemRoot"
$env:DOTNET_HOST_TRACE='1'
$env:DOTNET_HOST_TRACEFILE="$extract/run.trace"
$exe='.\OpenCiv2.Desktop-win-x64\OpenCiv2.Desktop.exe'
& $exe --storage-directory scope
# Choose the actual file created by Ctrl+S.
& $exe --storage-directory reopened --game loaded --load-save scope/Single-ca_b4000.oc2save
& $exe --storage-directory handoff
& $exe --storage-directory none --media absent
```

## Integration

Use the Windows branch commits separately. Storage and fixtures are `7dcf2cd5` and `5b2ce11c`. The isolated console regression is `c22c9d05`. The common desktop needs the saved-selection-first installation fallback from `bb86b049` and the Windows fullscreen hooks from `0ad9548c`. Windows video and the narrow notice dispatch are `4791d0a3`. Keep the Windows provider and its rebuild inputs when integrating the common packager with `78d4ddf2`. Have the common packager supply content/assets, content/fonts, content/media and the verified video directory before notice generation where required. Reuse its content selection once available. The win-x64 AOT lock correction `fdb71369` and shared AOT metadata/diagnostics changes `0e0efde3` are separate. Recheck other RID locks independently. Re-run shared validation after integration. No merge or push performed.
