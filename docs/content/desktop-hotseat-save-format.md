# Desktop hotseat saves: OC2DHT01/02/03

This profile persists an authenticated hotseat input phase or supported host event decision.
Owners carrying player authority require a complete task envelope and
are rejected by this game-only profile on both encode and decode. It combines
the [OC2HOT01/02/04/06 engine](native-hotseat-owner-format.md),
[OC2GRC01/02 gameplay resources](classic-gameplay-resource-format.md), private
desktop inputs and paused N03 countdown. It contains no Lua VM, unsupported suspended
mechanic, pending handoff or scenario/player task. Explicit custom rules are
supported in ordinary games and Classic scenarios. The task-bearing version 2
profile is defined below; single-player fallback remains separate work.

Capture occurs on the serialized desktop owner lane. It does not run F06 save
preparation, advance the game, close windows, change the active player or consume
RNG. Complete encoding precedes opening the atomic replacement; short writes and
failed finalization report failure. Classic HOT export keeps its distinct F06
semantics. Native saves use `.oc2save` and the product admits this profile by its
magic, never by a nearby script or package.

## Field order

All integers are little endian. A flag is a single byte, exactly 0 or 1. An
optional value has a presence flag followed by its payload when present.

1. Eight ASCII bytes `OC2DHT01`.
2. i32 engine byte count, followed by OC2HOT01/02/04/06 bytes without enabled task authority.
3. i32 resource byte count, followed by OC2GRC01/02 bytes.
4. Flag: prepare scenario text using the saved process's classic substitution
   state. Generated ordinary games retain their identity text preparation.
5. Cursor X and Y as i32 values.
6. Optional selected city, then optional pending city. Each is u16 slot + u32 token.
7. Optional paradrop unit (u16 slot).
8. Optional pending spaceship action (i32).
9. Suppress-wonders flag.
10. Optional selected unit (u16 slot + u32 token).
11. City-open flag, then city-dirty flag.
12. Timer: seconds (i32), blink (u32), elapsed 60 Hz ticks (u32), shown flag,
    registered flag, callback-pending flag, remaining callback milliseconds (i32).
13. SHA-256 of all preceding bytes, as 32 raw bytes.

Each nested codec's bounds and admission rules apply. Total bytes cannot exceed
their two maximum sizes plus 128 bytes. Negative/excessive lengths, invalid flags,
checksum failures and trailing bytes reject. Cursor and selected-city slot must
agree with the engine's saved input. Timer state requires registration when a
callback is pending; remaining delay is 0–500 ms and must be zero without a
pending callback. Decode has no filesystem, playback, interpreter or player
authority. Paths in OC2GRC01/02 are lookup identities, not permission to reopen files.

## Installation and resources

Generated, classic loaded and classic scenario hotseat games bind the same owned
resource set to live gameplay and native restoration. Setup still reads its
selected classic files; gameplay composition freezes names, preferences, future
mission/revolt/ransom text and declared sound alternatives. A failed resource
capture discards the candidate. Native restoration validates event lookup coverage
and creates a fresh graph from the saved world/rules/RNG; it does not rerun
F06 loading, S01 setup, N01 startup or scenario-loaded events.

The source game remains suspended while a candidate awaits its saved player's
password. Wrong passwords expose no private view. Cancellation or a failed
candidate preserves the source game. Successful authentication restores the view
and countdown, then permits installation. Time spent offline or authenticating
does not decrement the saved countdown. Subsequent native saves use the captured
resource set even if the original directories no longer exist.

The host's selected save directory remains the destination for preferences,
Hall of Fame and ordinary classic autosaves; loading a native game does not roll
back those application-wide files. Custom-rule autosaves use the separate
rule-bound HOT capsule and require classic content plus fresh seeds when loading.
The game-only profile excludes player/scenario tasks, scenario session authority
and unsupported in-progress operation states. Version 2 below adds
explicit player tasks; scenario authority remains separate.


## Explicit player tasks: OC2DHT02

Version 2 retains the version 1 field order through the timer. Its magic is
`OC2DHT02`; immediately before the checksum it adds an i32-length-prefixed,
nonempty OC2HPT01 [task archive](player-step-checkpoint-format.md#multi-seat-archive-oc2hpt01),
limited to 1 MiB. The total limit is both nested engine/resource maxima plus
1 MiB and 132 bytes. Empty task data encodes as version 1; an empty version 2
payload rejects. Version 1 retains its original encoding and excludes task-bearing
engines. Version 2 admits OC2HOT03 current-seat authority/private dialogs and
OC2HOT02 owners with only Ready, terminal or suspended tasks.

The optional desktop automation launcher owns this profile. `--script PATH
--steps VERSION` gives hotseat games a primary native Save action. Captures join
all per-seat explicit state, exact engine authority/history, resources, current
private view and timer on one owner call. Every task is at an interpreter-free
boundary; a paused uncommitted pure step is discarded while spent budgets and
committed phase/data remain. Pending command retirement completes before capture.
Coroutine stacks and scenario task authority are not admitted by this profile.

Loading requires the automation launcher (`--human` needs no original script
path). The provider first validates the source/schema/seat/history join, then
asks to approve the archived source. Approval cancellation creates no candidate.
The complete engine's grants remain inactive behind the saved player's password
check. Only after successful authentication does the task adapter claim exact
current-seat bindings and restore private prompts. Other seats have inert task
state and acquire fresh scoped bindings at their own normal return. Ready and
terminal states never start implicitly; explicit pause remains in effect.

Archived source takes precedence over a launcher-selected script. Files do not
reopen the original script or classic content folder, rerun setup, resubmit
commands or reconstruct an already accepted reply. Failed loads, cancelled
approval/password entry and replacement cleanup preserve the source game and
release candidate resources. No native player-task replay or unsupported pending
mechanic continuation is implied by this profile.

## Native package owners

OC2DHT01 also admits OC2HOT04 owners. The inner owner archives the native package,
scenario identity and native event bindings; OC2GRC01/02 captures the remaining
Classic gameplay text/names. Native event waves are excluded from Classic capture
and validation, because the package supplies their exact resources. Native event
text is literal and does not use Classic substitutions. The enclosing layout
is unchanged; its bound follows the expanded inner owner maximum.

Package starts use `Hotseat-Scenario.oc2save` as the primary save. Native restoration
still requires the saved player's authentication and runs neither setup nor F06
load events. OC2SCN02 autosaves are a separate profile requiring Classic content
and new RNG seeds, with the selected package retained inside the capsule.

## Scenario tasks and joint player state: OC2DHT03

Version 3 retains the version 2 field order, uses magic `OC2DHT03` and requires an
OC2HOT05 engine (or an OC2HOT06 engine with scenario authority enabled) plus a
nonempty OC2HST01 archive. Its task byte budget is 16 MiB;
the total bound is the engine/resource maxima plus that budget and 132 bytes.
Earlier versions continue to reject enabled scenario authority. The outer codec
recognizes the required task profile; the optional automation provider validates
its full source/schema/authority/history join before approval or construction.

OC2HST01 contains eight magic bytes, a started flag, next-task index (i32),
player-next scheduling flag, task count (i32), then each declared task in package
order: UTF-8 ID as an i32-length-prefixed block (at most 1,024 bytes) and a bounded
ScenarioStepCheckpointCodec block. A final block contains optional OC2HPT01
player tasks (empty means absent), followed by SHA-256 over all preceding bytes.
Flags are 0/1; counts are 0–32; unknown versions, excess lengths, invalid flags,
trailing bytes and checksum errors reject. The next index is zero for no tasks,
otherwise in range. Before first activation, started is false and the engine and
archive have no activated identities. After activation, every declared task occurs
exactly once with its declared source/API/state version and an active engine lease.
The saved cursor and exhaustive command history must match the engine; only the
retained pending command may be unfinished. Player tasks separately retain their
per-seat identity, suspension, source, schema and history checks.

The desktop automation launcher can explicitly enable native hotseat tasks during
package selection. One serialized scheduler runs player and scenario steps, finishing
an interpreter evaluation before switching tasks. Scenario tasks keep session
authority through handoff; player tasks conceal and suspend with their seats.
Scenario output/errors are never copied to player controls; only prompts visible
to the actual authenticated frontend are followed. Separate pause/cancel controls
are available when both task sets are present. Coroutine task sets remain playable
but cannot use this explicit-step save profile.

The saved package and gameplay resources supply all future inputs after source
removal. Loading asks for scenario/player script approval, then authenticates the
saved displayed player. Task reconciliation occurs before candidate installation;
paused and terminal state is retained, and accepted choices/effects are not submitted
again. Foreign scenario choices preserve the interrupted turn and return to its
player after resolution. Autosaves with enabled tasks remain unavailable. Concealed
handoff snapshots, arbitrary pending mechanics and hotseat replay remain separate.
