# Declared scenario engine/task image: OC2TASK1

Status: trusted desktop automation composition and native/WASM shared maintenance
coverage. The optional desktop host wraps this image with view inputs in
[OC2DSK01](desktop-scenario-checkpoint-format.md) for saving and loading. Browser
product integration is deferred.

The desktop task owner issues one lease per explicitly enabled catalog entry,
in declaration order. Existing coroutine execution remains supported. A catalog
must select `execution: "steps"` and a positive `stateVersion` for checkpointable
tasks. Lua remains behind Contracts; the desktop adapter, not the Lua library,
composes engine persistence and task state.

## Execution and capture

At most one explicit step is evaluated at a time. The scheduler retains its
current index while that step's interpreter is active, then advances to the next
entry after the transition disposes the interpreter. It skips non-running tasks
and stops task execution while the engine owns a pending command or is outside
its settled human-input yield. This admits a
full task checkpoint while a step's command or private choice is pending.
Coroutine tasks retain per-tick scheduling and do not admit checkpoint capture.

Pause/cancel apply to the set. A paused task can retain an unfinished interpreter;
that state is not checkpointable and must finish a step after resumption. Pause
does not freeze engine deadlines. Completed, cancelled and failed step entries,
leases and accepted command history stay retained until owner disposal. They are
needed to prove exact task completion/reconciliation; restoring a completed task
must not start an interpreter or replay its prefix. Raw task errors and hidden
observations do not enter frontend status text.

Capture requires every task at an interpreter-free step boundary and the engine
at its supported settled human-input yield. It captures every task and the
engine without ticking either. Exactly the declared tasks must be activated;
identities, versions, source hashes, requested grants and actual human recipient
intersection must match. Extra authority or missing tasks reject capture.

## File envelope

Integers are little endian. The file consists of:

1. Eight ASCII bytes `OC2TASK1`.
2. An i32 byte count and complete [OC2OWN01, OC2OWN02 or OC2OWN03](native-owner-state-format.md) engine
   checkpoint, bounded by that codec's maximum.
3. An i32 next-task index.
4. An i32 task count, 0–32.
5. For each task in declaration order: an i32 UTF-8 byte length and task ID
   (1–1024 bytes, strict UTF-8), then an i32 byte length and complete
   [OC2STEP1](scenario-step-checkpoint-format.md) checkpoint (at most 32,768 bytes).
6. SHA-256 of all preceding bytes.

The maximum file size is the engine limit plus 32 × (32,768 + 1,032) + 52 bytes.
Lengths are checked before reading/allocating their data. Trailing bytes, invalid
UTF-8, duplicate IDs/controllers, unmatched engine authority and invalid scheduling
indices reject. The index is zero for an empty set and otherwise less than count.
The engine and individual step codecs validate their own schemas and integrity.
A checksum does not authorize execution.

The [OC2PLAY1 joint image](player-scenario-checkpoint-format.md) may embed this
unchanged field sequence with an OC2OWN04 engine and a separate ordinary task
checkpoint. The joint owner supplies the already captured engine to the scenario
set so both use the same world and command boundary. The standalone scenario
host never approves ordinary player authority without that outer metadata.

## Restoration and ownership

Decode returns inert owned data, with source storage copied. The host separately
approves saved scenario authority and stages a fresh engine via
`RestoreNativeScenarioOwner`; it then passes that owner's returned leases and the
saved image to `DeclaredScenarioTasks.Restore`. The adapter validates the exact
archived catalog, enabled state, complete activated-task set, grant recipient
intersection, source hashes, API and state versions, identities and scheduler.
Each step reconciles every retained command against its restored private lease.
No interpreter is created until the restored task's next actual tick.

A failure during task reconstruction releases the staged tasks. The enclosing
host must dispose the candidate game and retain the previous installed owner;
this component API does not install desktop games. The OC2DSK01 host adds restored
presentation inputs, candidate installation and atomic file replacement. There is no fallback that silently runs a missing task
from its beginning or treats an ordinary classic save as a complete resume.

Tests use actual Lua transitions, treasury effects, pending and accepted private
choices, paused scheduling and completed/cancelled states across freshly restored
engine owners. They compare exact world bytes and RNG state and verify that a
completed task never creates a new interpreter. This is cleanroom integration
regression evidence, not an independent original-game observation.
