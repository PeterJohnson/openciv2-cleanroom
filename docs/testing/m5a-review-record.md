# M5a Linux play review record

**Open.** Use the [acceptance procedure](m5a-playability.md) for the
required actions. Record the build actually played. The links below are
cleanroom regression evidence on the identified builds. None of these
automated sessions counts as an unassisted playthrough or a comparison
with the original.

## Linux Release candidate

The [corrective record](../validation/m5a-corrective.json) identifies
source commit `1c5d9bb3` and per-assembly SHA-256 values for the .NET 11.0.101
SDK build. The desktop DLL digest is
`c1fb0490d580aed019981c8254ab5aa9bc1d79dc29f41932732d4a91879ddb7e`.
The title displayed Full graphics. All nine verified practice positions
opened in fresh 1200×850 processes and accepted wheel zoom without
altering the observed play state. At 150% scaling, checks covered the
800×600 title, map, city, production options and save chooser plus
1200×850 worker reassignment, city cycling and panoramas. No physical
listening or independent comparison was performed.

## Start a review

Build the [desktop](../BUILDING.md) and use a fresh storage directory for
the opening. With the full graphics package and fonts staged locally, for
example, run from the repository root

```sh
profile=$(mktemp -d)
printf "Review profile %s\n" "$profile"
dotnet src/OpenCiv2.Desktop/bin/Release/net11.0/OpenCiv2.Desktop.dll \
  --storage-directory "$profile" --renderer-settings "$profile/renderer.json" \
  --assets build/m2-browser-content/runtime --fonts build/local/_deps/dejavu-src
```

Use a fresh renderer profile for the default CPU renderer. To force one
renderer for a run, add `--map-renderer cpu` or `--map-renderer gpu`
(experimental). Record the active renderer and any fallback. The assets
directory is the prepared full graphics runtime, not an installation
directory. Check for **Full graphics** on the title before playing.

Use **Start a New Game** for bundled play. Keep that profile for any
restarts. Note the storage directory before closing. Start the mouse and
keyboard comparison from the same saved position. Keep a copy before
playing the first route. Do the preparation separately and use ordinary
controls throughout play. Use a working audio device. Never publish
passwords, private seat state or restricted art, game data or movies.

For each run attach the reviewer and date, commit, build and content identity,
seed or starting save digest, rules, player, options, input method, logical
size and scale. Log the turn, goal, actual steps, expected and observed
result, return point, captures and issue or retest links. Use the
[case IDs](../m5a-progress.md#dialogs) and [command IDs](../m5a-progress.md#command-routes)
to identify affected routes.

### Suggested order

1. Run the bundled 30-turn opening, then the 15-city empire, war and late
   game. Compare mouse and keyboard from identical copies. Include city
   cycling and clicking spent units. Watch for the map flashing through.
2. Run private hotseat handoffs and recovery. Try Ctrl+S on an eligible
   unanswered question outside text fields. Cancel, try an unwritable
   destination, then save and restart. Verify the same question and seat,
   a paused clock in the chooser and a continuing countdown after return.
3. Complete the focused checks at both sizes and fractional scales, listen
   on physical audio equipment and log independent classic comparisons.
   Keep the [procedure](m5a-playability.md) open during preparation.

Drag to pan, wheel to zoom and right-click to inspect. For Goto, hold
the left button or Shift-click, then select a destination. Escape cancels.
Ctrl+P offers independent local and foreign following for this seat and
session. See the [desktop controls](../BUILDING.md) for movement options.

## Optional practice positions

Nine synthetic native saves are available locally in `build/m5a/play-review`.
Use copies for focused practice. For example, add
`--game loaded --load-save "$positions/empire.oc2save"` to the desktop
command above after setting `positions=build/m5a/play-review`. The other
positions cover a stack, workers, production, trade, combat and three
spaceship stages. Expect placeholder names. These are separate from the
unassisted sessions and cannot establish a match to a classic position.

The [earlier launch checks](../validation/m5a-review-launches.json) ran
at 1200×850 on Linux with a separate empty profile per process.
The title showed Full graphics. Each of the nine verified saves opened
on the single-player map. The synthetic content lacks a complete menu
resource, so expect a notice above the map about using bundled commands.
The first virtual display stopped after the title and six save captures.
The last three saves (links, stack and workers) were checked on a new
display. These captures verify startup only. No orders were issued and
no turns were played.

To regenerate them after building MapProbe in Release, run

```sh
probe=tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll
positions=$(mktemp -d)
printf "Review positions %s\n" "$positions"
dotnet "$probe" --desktop-stack-fixture "$positions/stack.oc2save"
for subject in workers empire industry links; do
  dotnet "$probe" --desktop-order-fixture "$positions/$subject.oc2save" "$subject"
done
dotnet "$probe" --desktop-defense-fixture "$positions/battle.oc2save" battle
for subject in first fleet arrival; do
  dotnet "$probe" --desktop-ship-fixture "$positions/$subject.oc2save" "$subject"
done
```

The [local position manifest](../validation/m5a-review-positions.json)
pins the build and file hashes. Temporary media paths include a new
directory identifier on each run. For eight saves the indicated prefix
up to the first `oc2-hut-content-` path component matched the cited
earlier save byte for byte. No comparison is claimed for industry or
the later bytes. Record the actual digest of any regenerated input.

## Unassisted playthroughs

| Run | Related desktop evidence | Human result |
| --- | --- | --- |
| Opening, 30 consecutive turns | [Two automated openings](../m5a-progress.md#automated-opening), [worker assignment](../m5a-progress.md#worker-exercise) | Open |
| Established empire, 15 or more cities | [18-city traversal](../m5a-progress.md#established-empire), [Find City](../m5a-progress.md#find-city) | Open |
| Sustained war through a change of control | [Opponent pacing](../m5a-progress.md#opponent-pacing), [battle](../m5a-progress.md#battle-feedback), [capture](../m5a-progress.md#capture-and-capital) | Open |
| Late game, including construction and launch | [Trade](../m5a-progress.md#trade-links), [diplomacy](../m5a-progress.md#audiences-and-favors), [ships](../m5a-progress.md#spaceships), [endings](../m5a-progress.md#arrival-loss-and-endings) | Open |
| Private hotseat city turns and two handoffs | [City management](../m5a-progress.md#hotseat-city-management), [private turns](../m5a-progress.md#private-turns) | Open |
| Cold restart and recovery with a pending decision | [File selection](../m5a-progress.md#file-selection), [scenario messages](../m5a-progress.md#scenario-messages), [save destinations](../m5a-progress.md#save-destinations) | Open |

Record the [five focused checks](m5a-playability.md#focused-checks) alongside
these runs. Include matched mouse and keyboard sessions, the three effect
speeds, busy turns, and audible interruption and concealment. Isolated
[replay comparisons](../m5a-progress.md#motion-comparison) establish state
equality for their fixtures only. Keep separate editor sessions out of the
ordinary runs.

## Independent comparisons

Use [the same six tasks](m5a-playability.md#compare-with-classic-play) on
both sides. For each side identify source and version, starting view, goal,
actions, result and return. Record clicks, keystrokes, scrolls, modal
interruptions, focus corrections and any search or lost context. Explain
intentional differences and link fixes and repeat observations.

| Task | Original observation | Matched cleanroom observation | Review |
| --- | --- | --- | --- |
| Order a stack member | Open | Open | Open |
| Reassign a worker | Open | Open | Open |
| Change production | Open | Open | Open |
| Investigate disorder from a report | Open | Open | Open |
| Check ship readiness | Open | Open | Open |
| Complete a busy turn | Open | Open | Open |

The [historical setup sequence](../m1-original-setup-observations.md#observed-behavior)
does not cover these tasks. Follow the [evidence boundary](../architecture.md#1-cleanroom-and-compatibility-boundary).
M5a stays open until independent results and any necessary retests are linked.
