# Apple silicon MV14 and idle memory follow-up, 2026-12-25 UTC

This follow-up starts at `88fe2bc1` on `codex/m7-macos`. The
[earlier measurements](m7-macos.md) and candidate ZIP are unchanged.
Machine and pins match that record. Mac mini Mac16,10, M4, 16 GiB,
macOS 27.3 (26C62), arm64, one 1920×1080 display at 1×, Apple clang
21.0.0, macOS SDK 27.3, Python 3.13.18, .NET SDK 11.0.101 and
CoreCLR 11.0.1. Managed Release, CPU composition, unsigned.

## Results and integration

The [raw samples and local file hashes](m7-macos-idle.json) cover the
source tree committed as `87af1982`. The ZIP was built before committing
the same files. Integrate the shared test fix `5b62c550` independently.
The Mac desktop change `87af1982` requires shared Formats support
`696efa5e`. No browser or networking code changed. Formatting and
verification passed for OpenCiv2.slnx and solutions/OpenCiv2.App.slnx.

- ZIP at `build/packages/idle/OpenCiv2-osx-arm64.zip`, SHA-256
  `5079326cf7df9f69630f92e916b52890b7a2e1127d4c4a50e56bf8c467b5fb4d`.
  Extracted app at `/private/tmp/M7 Idle 京都 6a0212/OpenCiv2.app`.
- Bundled entry, cold resume and autosave passed 280, 138 and 56 checks.
  Matrix, binding and atlas probes used the earlier extraction's identical
  pinned assets and fonts. Bundle probes and performance used the new one.
  The desktop validator checked 1,588 compiled inputs. Its host list excludes
  MapProbe, so the three probe identities (matrix, atlas and performance)
  were checked against write_identity.expected_inputs for all 13 reported
  assemblies. Standalone presentation writes a directory.
- Riverbend used a fresh profile and process, an empty runtime root and
  the extracted apphost each time. The driver polled every 5 ms until the
  loaded composition, three slots and enabled Send were visible. After
  one second it sampled ps RSS ten times 100 ms apart. All 18 runs sent
  and confirmed a command with one effect and closed normally.

| Measure | Earlier ZIP | New ZIP | Limit |
| --- | ---: | ---: | ---: |
| Maximum idle RSS, 150 samples | 621.8 MiB | **340.5 MiB** | 512 MiB |
| Median startup | 769.0 ms | 800.0 ms | |
| Nearest-rank p95 / maximum startup | 791.0 ms | **810.8 ms** | 2,000 ms |

Both series use 15 measured launches after three scheduled warmups.
New warmups took 2,705, 858 and 817 ms. Maximum idle RSS including
warmups was 344.5 MiB. Startup peak memory was not sampled.

**First launch after extraction remains over two seconds.** Three more
independent extractions with clean profiles took 2,442, 2,174 and 2,154 ms.
The same diagnostic on the SHA-256 verified earlier ZIP took 2,108, 2,089
and 2,100 ms. The old binary was checked by archive digest instead of
comparing its compiled inputs to the changed sources. All six completed
the action and quit. The delay predates the change. These small samples
show a further slowdown and do not isolate its cause. They are separate
from the repeated-launch series. No system caches were flushed.

CPU dirty-world used 30 warmups and 300 measured frames per run.
All 2,700 matched fresh rendering. Every run met 16.7 ms p95 and
33.3 ms p99. These are offscreen timings only.

| Surface | Three p95 values (ms) | Three p99 values (ms) |
| --- | --- | --- |
| 1920×1080 1× | 8.01 / 5.28 / 5.16 | 9.06 / 5.84 / 5.46 |
| 3840×2160 1× | 8.22 / 8.26 / 7.99 | 8.51 / 8.58 / 8.42 |
| 5120×2880 2× | 10.13 / 10.04 / 10.36 | 10.48 / 10.43 / 11.20 |

## Why MV14 failed

The old native matrix reproduced the exact-color failure. Unit 6 is a
stock foot unit. Substituting Armor also failed. The prepared 64×48
unit 6 mask had **zero** opaque texels at 1×. At its center the cached
straight tint was #f4eee1 with alpha 253/255. Sampling the composited
frame for the unblended color cannot establish correct rendering.

The test now compares all 598 pixels in the original body window
exactly against separately drawn ground, shadow and tinted sprite.
The veteran marker covered two pixels at the top of the window, so
the comparison pose omits it. The cache test independently checks
each unit 6 alpha and straight color at both densities. The existing
synthetic unit 32 has an opaque interior and a transparent hole.
The test requires the exact neutral color and checks the hole there.
Renderer, sampling, artwork and tolerances are unchanged.

## Idle memory

The old extracted app reproduced at 618.7 MiB in one diagnostic run.
The old loader kept a 249,808,905-byte pack in a single managed array.
Mac desktop and native MapProbe now stream the pinned bytes once into
a private, immediately unlinked file while hashing. They keep the palette
and index in memory and copy the requested ranges with serialized seeks.
The source can change or disappear after admission. No mutable backing
is exposed. Failed admission closes the handle immediately. Successful
snapshots live with the atlas until handle collection or process exit.
Allow 250 MiB of temporary disk per live pack, including during replacement.
Other platforms retain the in-memory loader. The async loader is unchanged.

## Verification

- Locked restore, Release builds and seven P03 xUnit cases passed with
  no skips. Native CPU matrix passed 31 boards and 317 explicit sprite
  identities. Standalone retained/fresh presentation passed 280 frames.
  All 368 map bindings and 2,105 decoded images passed the pack/Pillow check.
- The extracted ZIP passed inventory, local CoreCLR, arm64, plist, execute
  permissions, notices, optional dependency exclusion and missing-media
  checks. A same-length change to the final atlas byte failed SHA-256
  admission as required and left the test temporary directory empty.
- Binding, turn timer and hotseat owner probes passed.
- Diagnostic iterations included a test-only local name collision, a
  comparison that included the veteran dot, a test-host help mode mismatch
  and a zero-case filter followed by an invalid pre-enumeration argument.
  Only the corrected seven-case execution counts. A development launch
  took 2,315 ms during formatting, then 951 ms on repeat. Neither belongs
  to the extracted release sample.
- This run excludes Native AOT, Linux M6 networking, shared browser work,
  GPU and physical device qualification. Earlier open items retain their
  recorded scope.

## Reproduction on this worktree

Use the pinned tools and content from the earlier record. The local
build/m7/follow-env sets the new extracted directory, archive path and
tool paths. Use fresh output paths for a new run. The ignored timing
driver uses the same M2 Swift helpers and checks as the earlier record.
It drives the foreground window, so run it alone on an idle desktop.

```sh
source build/m7/follow-env
dotnet restore solutions/OpenCiv2.App.slnx --locked-mode
dotnet build tests/OpenCiv2.MapProbe -c Release --no-restore
dotnet build tests/OpenCiv2.Base.Tests -c Release --no-restore
dotnet tests/OpenCiv2.Base.Tests/bin/Release/net11.0/OpenCiv2.Base.Tests.dll -preEnumerateTheories -filterVSTest 'DisplayName~P03.'
python3 tools/dotnet/package_desktop_macos.py --output build/packages/idle
python3 tools/dotnet/test_desktop_macos.py "$Z"
mkdir "$D"
ditto -x -k "$Z" "$D"
mkdir "$D/empty"
python3 tools/dotnet/package_desktop_macos.py --verify "$APP"
python3 "$M/bench-idle.py"
python3 "$M/fresh-idle.py"
Z="$PWD/build/packages/candidate/OpenCiv2-osx-arm64.zip" python3 "$M/fresh-before.py"
python3 tools/dotnet/build_map_art_cases.py "$M/art"
dotnet "$PROBE" "$R/assets" "$R/fonts" "$M/matrix-final" --matrix "$M/art"
dotnet "$PROBE" "$R/assets" "$R/fonts" "$M/atlas-final.json" --atlas-pixels
python3 tools/check_map_assets.py --pack "$R/assets/data/atlas-hd.pack" --decoded-report "$M/atlas-final.json"
for t in desktop-binding turn-timer hotseat-owner presentation; do
  dotnet "$PROBE" "$R/assets" "$R/fonts" "$M/$t-final.json" "--$t-checks"
done
for t in startup resume autosave; do
  dotnet "$PROBE" "$R/assets" "$R/fonts" "$M/bundled-idle" "--bundled-$t-checks"
done
dotnet "$PROBE" "$R/assets" "$R/fonts" "$M/dirty-idle.json" --performance dirty-world
```
