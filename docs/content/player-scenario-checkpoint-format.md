# Joint player/scenario task image: OC2PLAY1

Status: trusted desktop task composition with shared native/WASM maintenance
coverage. The [desktop wrapper](desktop-scenario-checkpoint-format.md#joint-player-and-scenario-tasks-oc2dsk02)
supplies controls, view-state wrapping and atomic file installation for native
scenario owners. This format stores explicit task data, never VM stacks.

## Ownership and execution

`PlayerScenarioTasks` owns one optional-start ordinary player step task and the
explicitly enabled scenario task set. The ordinary source includes a display name,
exact UTF-8 source and positive state version. Constructing a fresh owner does not
start that player task or issue its lease. Only explicit Start binds an ordinary
player automation capability. Scenario startup retains the catalog's existing
explicit enabling requirement. Neither profile can acquire the other's authority.

The joint scheduler retains whose turn is next and completes an active step
interpreter before switching profiles. This avoids admitting another task's
private choice while a step is mid-evaluation. At most one step interpreter is
active at a time; scenario coroutine tasks retain their existing scheduling and
prevent durable capture. Pause/cancel controls are independent for the player and
scenario set. Engine decisions and deadlines continue independently of task pause.

Ready, paused and terminal player states are retained. Starting again after a
terminal task requires settled human input and releases its old binding before
creating a fresh task. Cancellation preserves already committed effects and
accepted inputs; a queued cancellation must settle before restart. Commands needed
by either task set remain retained. Disposing the joint owner releases both sets.

## Envelope

All integers are little endian. The file contains these fields in order:

1. Eight ASCII bytes `OC2PLAY1`.
2. i32 byte count plus a complete [OC2TASK1](declared-scenario-checkpoint-format.md)
   scenario engine/task image. Its owner may be [OC2OWN04](native-owner-state-format.md)
   when an ordinary player lease exists. With scenario scripting disabled, the
   embedded scenario task set, grants and scheduler are empty/zero.
3. i32 byte count plus strict UTF-8 player display name, at most 1,024 bytes,
   nonblank and without NUL.
4. i32 byte count plus exact strict UTF-8 player source, at most 65,536 bytes.
5. u32 positive player state version.
6. u8 next-profile flag: 1 for player, 0 for scenario. Other values reject.
7. u8 player-task presence. If 1: i32 byte count plus a complete
   [OC2PST01/02](player-step-checkpoint-format.md) player checkpoint. If 0, the task
   remains Ready and the engine must contain no ordinary automation authorization.
8. SHA-256 of all preceding bytes.

The maximum is the OC2TASK1 maximum plus OC2PST01 maximum plus 65,536 + 1,024 +
62 bytes. Every block length is checked against its codec limit before reading.
Unknown flags, invalid UTF-8, missing/trailing data and failed integrity reject.
When a player checkpoint exists, its source SHA-256 and state version must match
these archived fields, and its full identity must equal the engine's sole ordinary
automation authorization. Each inner codec retains its independent validation.

## Capture and restoration

Capture requires all step interpreters released and an admitted full engine
boundary. It captures the ordinary task, the engine including its lease, and the
scenario task set on one serialized lane without ticking any of them. Missing
metadata, extra bindings or unsupported pending mechanics reject capture.

Decode is inert. A trusted enclosing host must explicitly approve the archived
ordinary source and scenario grants, restore the exact engine with those approved
identities, and pass its returned clients to `PlayerScenarioTasks.Restore`.
Restoration checks the archived catalog, source hashes, schemas, authority,
submission cursors and retained command results. It creates no interpreter until
a later eligible tick. Paused states remain paused, Ready stays unstarted, and
completed/cancelled/failed tasks do not run their prefixes again. A mismatch must
discard the candidate; it must never silently restart the source. Classic game
saves still omit automation continuation.
