# M5b artwork checks on Linux

Use a fresh output path under the checkout for each run. Keep the M5a
playtest checkout and its graphics, practice saves and profile unchanged.
Use Release builds of the root and App solutions and the pinned HD and
DejaVu inputs described in [BUILDING](../BUILDING.md). The Python driver
requires Pillow and the repository X11 input dependencies. These commands
use a private KWin virtual screen with Xwayland. The host needs a working
GPU for the GL checks. Run from the worktree root.

```sh
set -e
out=build/m5b-review/retest
mkdir -p "$out"
app=src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll
probe=tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll
map=tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll
art=build/m2-browser-content/runtime
fonts=build/local/_deps/dejavu-src
run_display() {
  log=$1
  shift
  python3 -B tools/dotnet/run_xwayland_virtual.py --screen 2100x1500 --compositor-log "$log" "$@"
}
exercise_art() {
  case_name=$1
  shift
  run_display "$out/$case_name.log" python3 -B tools/dotnet/run_artwork_desktop.py \
    "$out/$case_name" "$probe" "$app" "$art" "$fonts" "$@"
}
exercise_art partial --width 1200 --renderer gpu
exercise_art seats --width 1200 --hotseat
exercise_art small --width 800 --hotseat --classic --scale 1.5 --renderer gpu
exercise_art override --width 800 --hotseat --classic --with-hd --explicit
exercise_art full --width 1200 --classic --complete --with-hd
exercise_art standalone --width 800 --classic --complete --scale 1.5 --renderer gpu
exercise_art mixed --width 1200 --base default
exercise_art hd --width 800 --base hd
exercise_art temporary --width 800 --classic --temporary --with-hd
exercise_art alder --width 1200 --alder
```

Alder Valley starts twice and checks the installation and scenario colors
in separate windows. The temporary case checks that recovery keeps the
capture and a subsequent ordinary game has no remembered installation.

The first run needs no artwork arguments. The driver builds an authored
SCN, uses real title controls, opens the scenario, saves natively, removes
the source directories from their original locations and starts a second
process. Inspect the color markers and compare the entry and recovery
receipts. The pink Lantern should survive the malformed BMP and appear on
the map and in orders, Defense Minister, production and Civilopedia. Look
for the large city and small attitude portraits with PEOPLE installed.
The second scenario lacks RULES.TXT and uses a green marker. Cancel once,
open it, return to the first scenario and start an ordinary game. The
installation's unit is orange. In the explicit case, the green adjacent
file must lose to the supplied pink override. For complete overrides the
pink BMP must beat the orange GIF. Check each private handoff for disclosure.

```sh
check_view() {
  dest=$1
  mode=$2
  shift 2
  run_display "$out/$dest-$mode.log" dotnet "$map" "$art" "$fonts" "$out/$dest" "--$mode-checks" "$@"
}
for phase in prepare edit restore
do
  run_display "$out/editor-$phase.log" dotnet "$map" --captured-editor "$out/captured" "$phase"
done
for world in "" generated-
do
  for layer in base declared
  do
    for step in startup resume
    do
      check_view "${world}package-$layer" "${world}package-$step" "$layer"
    done
  done
done
check_view hd-owner bundled-startup
check_view art-owner bundled-startup "$out/standalone/absent"
for owner in hd-owner art-owner
do
  check_view "$owner" bundled-resume
  check_view "$owner" bundled-autosave
done
for saved in single-expected.json hotseat-expected.json storage/next-turn.txt
do
  cmp "$out/hd-owner/$saved" "$out/art-owner/$saved"
done
for mode in editor single-player-file hotseat-file hotseat-replay encyclopedia-ui package-editor turn-timer desktop-binding advisor-ui presentation gpu-presentation launch-ui herald-ui ending-ui
do
  check_view "$mode" "$mode"
done
python3 -B tools/dotnet/build_map_art_cases.py "$out/map-input"
dotnet "$map" "$art" "$fonts" "$out/cpu" --matrix "$out/map-input"
run_display "$out/gpu.log" dotnet "$map" "$art" "$fonts" "$out/gpu" --gpu-matrix "$out/map-input"
```

The paired audits cover world, both random streams, unanswered decision,
submission cursor, notices and continuation. Inspect the editor's
`rule-icons/supplied-*.png` alongside HD city, throne and spaceship
compositions. Verify retained/fresh results independently on CPU and GPU.
CPU versus GPU pixel differences are diagnostic. Keep human play review,
physical device tests and independent original-game observations separate.
