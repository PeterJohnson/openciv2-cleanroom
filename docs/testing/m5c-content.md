# Linux desktop sound and Civilopedia checks

Use a new worktree output directory for every run. Build the root and App
solutions in Release and prepare the pinned [desktop inputs](../BUILDING.md)
and native audio provider. Use the same KWin, Xwayland, X11 input, Pillow
and screenshot dependencies as [M5b](m5b-artwork.md), plus Tesseract with
English data and a C compiler. Run in Bash from the worktree root.

## Scenario and cold process

Only the application copy below gets the test audio provider. It records
the PCM passed by the desktop after selection, decoding and mute handling.
Keep that copy out of the distribution and out of listening tests.

```bash
set -e
out=build/m5c/retest
mkdir -p "$out/bin"
release=src/OpenCiv2.Desktop/bin/Release/net11.0
cp -a "$release/." "$out/bin/"
cc -shared -fPIC tests/desktop_audio_probe.c -o "$out/bin/liboc2_audio.so"
probe=tests/OpenCiv2.FoundationProbe/bin/Release/net11.0/OpenCiv2.FoundationProbe.dll
map=tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll
art=build/m2-browser-content/runtime
fonts=build/local/_deps/dejavu-src
run_display() {
  log=$1
  shift
  python3 -B tools/dotnet/run_xwayland_virtual.py --screen 2100x1500 --compositor-log "$log" "$@"
}
scenario_check() {
  name=$1
  shift
  run_display "$out/$name.log" python3 -B tools/dotnet/run_artwork_desktop.py \
    "$out/$name" "$probe" "$out/bin/OpenCiv2.Desktop.dll" "$art" "$fonts" \
    --content --width 1200 "$@"
}
for triple in ddd ooo ooc oco occ coo coc cco ccc; do
  for seat in single hot; do
    flags=()
    case $triple in
      o*) flags+=(--base hd --sources "${triple:1}") ;;
      c*) flags+=(--classic --sources "${triple:1}") ;;
      ddd) flags+=(--sources dd); if [[ $seat == single ]]; then flags+=(--replace-content); fi ;;
    esac
    if [[ $seat == hot ]]; then flags+=(--hotseat); fi
    scenario_check "fixed-$triple-$seat" "${flags[@]}"
    dotnet "$map" --scenario-bases "$out/fixed-$triple-$seat"/storage/*-Scenario.oc2save "$triple"
  done
done
python3 -B tools/dotnet/desktop_content.py "$out"
scenario_check retry --retry-content --hotseat
scenario_check saved --classic --media-settings
scenario_check once --classic --media-settings --temporary --hotseat --damage empty
scenario_check free --classic --sources oo --damage free
for fault in home bad unreadable mute; do
  scenario_check "fault-$fault" --classic --sources cc --damage "$fault"
done
```

The driver enters seed 123 through Settings. The final comparison checks
the scenario world, both random streams and gameplay archive before combat.
The letters select artwork, ordinary effects and articles in order.
Use d for the legacy game default via explicit switches, o for Modern and c for Classic.
Inspect the screenshots and logs, including the Anarchy description,
Lantern portrait and article, and the combat after loading. Compare the
PCM markers with the [acceptance record](../validation/m5c-content.md).
The driver moves the source trees between processes. Keep the entire run
private, including the native saves, profile, captures and diagnostic logs.

## Bundled rules, replay and settings

```bash
probe_check() {
  local id=$1 mode=$2
  shift 2
  run_display "$out/$id-$mode.log" dotnet "$map" "$art" "$fonts" "$out/$id" "--$mode-checks" "$@"
}
dotnet "$map" --content-checks "$out/settings"
dotnet "$map" --encyclopedia-content-checks "$out/book"
cp -a "$out/fixed-ccc-single/absent" "$out/live"
for triple in ddd ooo ooc oco occ coo coc cco ccc; do
  probe_check "bundled-$triple" bundled-startup "$triple" "$out/live"
done
mv "$out/live" "$out/retired"
for triple in ddd ooo ooc oco occ coo coc cco ccc; do
  probe_check "bundled-$triple" bundled-resume "$triple" absent
  cmp "$out/bundled-ddd/storage/next-turn.txt" "$out/bundled-$triple/storage/next-turn.txt"
  for mode in single hotseat; do
    cmp "$out/bundled-ddd/$mode-expected.json" "$out/bundled-$triple/$mode-expected.json"
  done
done
probe_check bundled-ccc bundled-autosave ccc absent
for prefix in "" generated-; do
  for variant in base declared; do
    probe_check "${prefix}pack-$variant" "${prefix}package-startup" "$variant"
    probe_check "${prefix}pack-$variant" "${prefix}package-resume" "$variant"
  done
done
probe_check replay ordinary-replay "$out/fixed-ddd-hot/away"
for mode in hotseat-owner hotseat-replay turn-timer single-player-file hotseat-file encyclopedia-ui desktop-binding editor package-editor presentation gpu-presentation; do
  probe_check "check-$mode" "$mode"
done
```

## Corrective cases

Use a fresh output directory, the shell functions above and the automation
Release build. Keep the production provider intact. Use the two copies only
for recording submissions.

```bash
for catalog in external embedded; do
  scenario_check "catalog-$catalog-single" --classic --sources cc --catalog "$catalog"
  scenario_check "catalog-$catalog-hot" --classic --sources cc --catalog "$catalog" --hotseat
done
for case in bad empty unreadable large missing home free; do
  scenario_check "event-$case" --classic --sources cc --damage "event-$case"
done
OMP_THREAD_LIMIT=1 python3 -B tests/desktop_event_diagnostics.py "$out"
scenario_check queue --classic --sources cc --damage queue
scenario_check queue-hot --classic --sources cc --damage queue --hotseat
mkdir -p "$out/audio-probe"
cp -a "$(dirname "$map")/." "$out/audio-probe/"
cp "$out/bin/liboc2_audio.so" "$out/audio-probe/"
OC2_TEST_PCM="$PWD/$out/held.pcm" OC2_TEST_DEVICE_LOG="$PWD/$out/held.device" \
  OC2_TEST_HOLD=1 dotnet "$out/audio-probe/OpenCiv2.MapProbe.dll" \
  --event-audio-checks "$out/catalog-external-single/storage/Single-Scenario.oc2save"
PYTHONPATH=tools/dotnet python3 -B - "$out/held.pcm" <<'PY'
import sys
from pathlib import Path
from desktop_content import playback
assert playback(Path(sys.argv[1])) == [3000, 3001] * 3
PY
```

Inspect the scenario briefing and Graphics Options in each event-only run.
Expect a category and count, with no event filenames, script details or
paths in the summary. Combat must still submit 3001. Only the home case
should also submit 2000. The free case requests an absent CATAPULT and
should submit the matching free effect. Full catalogs submit 3000 through 3028, then
2029 and combat 3001. Opening the native save offline should only submit
the next combat. The two queue runs save again after toggling Sound and
compare the world, both random streams and the gameplay archive. The held-device trace should read `OCOCOCOCOCOC`.
Inspect `check-encyclopedia-ui/advance-expiration.png` for the prefix
and two navigable wonders with standard facts suppressed.

Use an ordinary generated SAV from the replay check above. Give the authored
test tribes distinct colors and city lists, and enable founding for the
hotseat fixture. Run the legacy automation drivers on separate displays.

```bash
dotnet "$probe" --desktop-artwork "$out/classic"
python3 - "$out/classic" <<'PY'
import sys
from pathlib import Path
folder=Path(sys.argv[1])
p=folder/"RULES.TXT"
s=p.read_text()
for i in range(21):
 s=s.replace(f'Leader,Leader,1,1,0,tribes {i},',f'Sailor{i},Pilot{i},0,{i%7+1},0,tribes {i},')
p.write_text(s)
(folder/"CITY.TXT").write_text("".join(f"@tribes {i}\nNorth\nSouth\n@STOP\n" for i in range(21))+"@DEFAULT\nValley\n@STOP\n")
PY
cp -a "$out/classic" "$out/settlers"
sed -i 's/^units 0,no,0,2,0,1,1,3,1,10,0,0,nil,0/Settlers,no,0,2,0,1,1,3,1,10,0,5,nil,0/' "$out/settlers/RULES.TXT"
host="$PWD/src/OpenCiv2.Desktop.Automation/bin/Release/net11.0/OpenCiv2.Desktop.Automation.dll"
cp "$out/replay/generated-False/saves/Generated.SAV" "$out/source.sav"
run_display "$out/native.kwin" python3 -B tools/dotnet/run_native_scenario_desktop.py \
  --content "$PWD/$out/classic" --save "$PWD/$out/source.sav" --probe "$probe" \
  --output "$PWD/$out/native.json" --scenario-scripts --adapter dotnet "$host"
run_display "$out/hot.kwin" python3 -B tools/dotnet/run_hotseat_desktop.py \
  --content "$PWD/$out/settlers" --native-scenario --probe "$probe" \
  --output "$PWD/$out/hot.json" --scenario-scripts --native-save \
  --custom-scenario data --turn-event initial --adapter dotnet "$host"
run_display "$out/branch.kwin" python3 -B tools/dotnet/run_hotseat_desktop.py \
  --content "$PWD/$out/settlers" --native-scenario --probe "$probe" \
  --output "$PWD/$out/branch.json" --scenario-scripts --native-save \
  --custom-scenario data --adapter dotnet "$host"
```

For the separate recording control, repeat the native command above
with a new output and compositor log and add `--record-replay` before
`--adapter`. Use a disposable copy of the authored input directory. This
driver temporarily moves it while replaying. The acceptance run allowed
a 6 GiB managed heap (`DOTNET_GCHeapHardLimit=0x180000000`). Allow several
GiB of free disk for the variants. Keep sources and compiled inputs
unchanged while the drivers check build identity.

## Listening and personal installation review

Use the production Release directory. Start with low volume on a real Linux
output. The automated marker waves differ by as little as one quantization
step. Make audible tones in a **copy** of the authored fixture for listening.
After the matrix above, run the following in the same shell. On the
acceptance machine a separate copy is already prepared. To use it, set
`manual="$PWD/build/m5c-review/manual"` and skip directly to the `play_local`
function with the Release, art and font variables from the first block.

```bash
manual="$PWD/$out/listen"
mkdir -p "$manual/storage"
cp -a "$out/fixed-ddd-hot/away" "$manual/home"
cp -a "$out/fixed-ddd-hot/offline" "$manual/isles"
python3 - "$manual" <<'PY'
from pathlib import Path
import math, struct, sys, wave
for layer, hz in (("home", 220), ("isles", 660)):
    for i, name in enumerate(("Bell.WaV", "LargeXpl.wav")):
        path = Path(sys.argv[1], layer, "SoUnD", name)
        with wave.open(str(path), "wb") as stream:
            stream.setparams((1, 2, 8000, 0, "NONE", ""))
            stream.writeframes(b"".join(struct.pack("<h", round(
                3000 * math.sin(2 * math.pi * n * (hz + i * 220) / 8000)
            )) for n in range(3200)))
PY
play_local() {
  dotnet "$release/OpenCiv2.Desktop.dll" --assets "$art" --fonts "$fonts" \
    --storage-directory "$manual/storage" --renderer-settings "$manual/renderer.json" "$@"
}
play_local
```

1. In Settings enter world seed 123. Choose Play a Scenario, select
   `$manual/isles/art.scn` and give `$manual/home` as the classic data
   folder. Use Scenario People 4, with Scenario People 1 as the second
   human in hotseat. Accept the other defaults. Expect one 660 Hz
   event tone. Inspect the pink unit, open its portrait and read the beacon
   article. Check Civilopedia → Governments → Anarchy for the Modern article about revolution. Launch with
   `--civilopedia default` to repeat the original home-article check.
2. Save natively before attacking. Close Help and use the active unit
   (leave view mode with V if needed). Move right, decline the emissary
   if asked and confirm the attack.
   Listen for 880 Hz. Quit, rename both input folders and start
   `play_local` again. Load the native save. Confirm the article and attack
   again without a second event tone. Repeat with Sound disabled in Game
   Options. Restore the folders and try local hotseat. Check for silence
   at the private handoff and for no previous-seat article or queued cue.
3. Set `CLASSIC` to an absolute personal installation directory.
   Run `play_local --sounds "$CLASSIC" --civilopedia openciv2`, then
   `play_local --sounds openciv2 --civilopedia "$CLASSIC"`, then
   `play_local --classic-art "$CLASSIC" --sounds "$CLASSIC" --civilopedia "$CLASSIC"`.
   Start bundled rules, inspect the sources in Graphics Options, follow
   Help links and try combat. Repeat with a personal SCN and its required
   gameplay data. Check scenario overrides against known sounds and prose.
   Record device, build, sources, results and any missing or suppressed
   subjects locally. Do not publish private inputs or saves.
