# Desktop scenario continuation: OC2DSK01–OC2DSK03

The optional desktop automation host saves explicitly enabled, all-step native
scenario task sets at settled human input or a supported ordinary turn-entry
event text acknowledgment. The image contains the
complete [engine/task checkpoint](declared-scenario-checkpoint-format.md) and the
desktop inputs that gameplay callbacks can read. Browser product integration,
coroutine stacks and other pending classic event stacks remain open. Declared scenario
command replay is supported without running producer tasks; player-step replay remains open.

## Envelope

All integers are little endian. The ordered fields are:

1. Eight ASCII bytes `OC2DSK01`.
2. An i32 length and a complete OC2TASK1 image, bounded by that codec's maximum.
3. Cursor X and Y, each i32.
4. Selected city, then pending city: each has a presence byte and, when present,
   a u16 slot and u32 lifetime token.
5. Pending paradrop unit: a presence byte and optional u16 slot.
6. Pending spaceship civilization: a presence byte and optional i32 value.
7. Wonder-presentation suppression byte.
8. Selected unit: a presence byte and optional u16 slot and u32 lifetime token.
9. City-open byte and city-dirty byte.
10. SHA-256 of all preceding bytes.

Boolean and presence bytes are strictly zero or one. The envelope adds at most
84 bytes to the OC2TASK1 maximum. Invalid lengths, flags, checksums and trailing
bytes reject. Slot/token values retain their meaning; ordinary frontend target
validation still governs subsequent commands. View data grants no authority.

The view holds no controls, devices, interpreter state or mutable engine objects.
Restoration preserves the saved cursor instead of the fresh-game recentering
behavior. Open/dirty city state and pending presentation actions retain their
normal explicit operation scheduling; drawing remains read-only.

## Desktop lifecycle

The Save action is available only when every task has disposed its step
interpreter and the engine has one frontend at a supported OC2OWN01/OC2OWN02/OC2OWN03
boundary. Pending or accepted scenario choices can coexist with settled human
input. The supported pending player command is a turn-entry event text
acknowledgment or nested GiveTechnology decision, including one accepted queued
reply. Nested government/emissary/report prompts use the version 3 owner state. Other outstanding player
commands, extra bindings and owner workflows reject capture. The
ordinary/classic continuation and autosave guards stay in place for scripted
games; this format uses a separate trusted persistence owner.

Capture validates and encodes the whole image before opening a file. The desktop
writes a new temporary file beside the destination, flushes it, and replaces the
destination with one rename. Failure cleans up the temporary file. It never runs
a game command or advances a task as part of saving.

New / load game in the optional automation host recognizes the envelope. Before
binding saved authority it asks the player to resume the named declared tasks.
Cancellation retains the installed game. It then stages a fresh engine, binds
pure rule hooks/calculations against the saved rule definitions and checks their
fingerprints, reconstructs tasks against the returned private leases, and restores
the desktop inputs. For a pending player event, installation explicitly follows
the saved command ID through the frontend before displaying its prompt; this
also works when the old frontend already drained every update. No task
interpreter runs during reconstruction. The candidate
and its controls are prepared before the previous game is disposed. Malformed
images and failed admission cannot replace the active game.

New saves wrap the native package, task sources and desktop inputs in OC2DSK03,
with the remaining classic gameplay resources described below. Earlier unwrapped
OC2DSK01/OC2DSK02 files remain readable with their selected classic installation
and a valid seed. Saving a loaded older file upgrades it to the resource envelope.
The optional host's initial command-line `--human --game loaded` request enters
the same load and approval UI.

## Joint player and scenario tasks: OC2DSK02

Version 2 uses magic `OC2DSK02` and replaces the length-prefixed OC2TASK1 payload
with a complete [OC2PLAY1 image](player-scenario-checkpoint-format.md). The desktop
view fields and SHA-256 follow unchanged. Its maximum is the OC2PLAY1 maximum
plus 84 bytes. Version 1 remains readable and retains its exact encoding.

The optional launcher selects this profile with `--script PATH --steps VERSION`,
where VERSION is the positive state schema used by the player step task. Start is
explicit. Player pause/resume/cancel controls and scenario pause/resume/cancel
controls are independent, but their tasks share one serialized scheduler. Scenario
errors and results are never copied into ordinary player status. A saved Ready
task remains Ready; paused and terminal states also retain their behavior.

Native scenario saves include enabled scenario tasks, the archived player source,
its name/schema and state, complete native engine authority and desktop inputs.
Save is enabled only at the joint owner's supported checkpoint. Pending player
dialogs use OC2OWN04. Both script profiles must have disposed their current step
interpreters. Atomic installation uses the same temporary-file/flush/rename path
as version 1. Neither capture nor reconstruction executes a script step.

Loading explicitly describes the archived player script and its ordinary command
authority, along with any privileged scenario tasks. Approval occurs before new
leases are created; cancellation keeps the current game. The loader passes only
the approved matching ordinary identities to engine restoration and reconciles
both task sets before installing the candidate. A pending player prompt is followed
through the restored frontend even if its update queue was already drained.
Loading with `--human` uses the archived source; the original player script and
scenario package mounts are not needed. Unwrapped version 2 images still need
classic supporting content; new OC2DSK03 saves capture it.

Ordinary single-player tasks use the separate [OC2DSP01 desktop image](desktop-single-player-save-format.md);
hotseat uses its own owned desktop profiles. Player-step replay remains unsupported:
recording rejects both an unwrapped OC2DSK02 image and an OC2DSK03 image containing
it, even when the archived task is Ready. The coroutine launcher retains its
nonpersistent workflow. Browser delivery remains deferred.

## Captured desktop resources: OC2DSK03

New single-player scenario/task saves use this outer envelope. All integers are
little endian; ordered fields are:

1. Eight ASCII bytes `OC2DSK03`.
2. An i32 length and complete OC2DSK01 or OC2DSK02 checkpoint.
3. An i32 length and complete OC2GRC01/02 classic gameplay resource collection.
4. SHA-256 of all preceding bytes.

The inner checkpoint keeps its original layout and limits. The resource component
uses `ClassicGameplayResourcesCodec`'s 144 MiB limit; the outer maximum is the
selected task provider's checkpoint maximum plus that limit and 48 bytes.
Truncation, negative/oversized lengths, unsupported or nested outer magic,
resource integrity failures and trailing bytes reject before candidate installation.
The task provider independently validates the inner engine/task/view join.

The resource set captures future city names, mission/revolt/ransom text and
remaining classic media lookups, including declared absence. The native content
archive supplies native scenario events and audio. Paths are opaque lookup
identities during restoration; they never authorize reads from recorded locations.
Loading needs neither the original directories nor a new seed, runs no F06/S01
startup, and retains the normal explicit script approval. Repeated saves retain
the same resources. Recording a restored scenario uses these resources for its
existing native owner replay profile. Player-step recording remains guarded.
