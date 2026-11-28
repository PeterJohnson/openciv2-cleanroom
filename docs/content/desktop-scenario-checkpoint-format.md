# Desktop scenario continuation: OC2DSK01 and OC2DSK02

The optional desktop automation host saves explicitly enabled, all-step native
scenario task sets at settled human input or a supported ordinary turn-entry
event text acknowledgment. The image contains the
complete [engine/task checkpoint](declared-scenario-checkpoint-format.md) and the
desktop inputs that gameplay callbacks can read. Browser product integration,
coroutine stacks, other pending classic event stacks and scenario replay remain open.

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

The native package and task sources come from the image; removing their original
mounts does not restart or lose a task. This currently remains a hybrid content
host: the selected classic content installation supplies other gameplay text and
services. Original-file-free native content and relocation of those external
resources retain their separate M5 gates. The optional host's initial command-line
`--human --game loaded` request enters the same load and approval UI.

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
scenario package mounts are not needed. Classic supporting content is still needed.

Player steps can run on generated and ordinary loaded single-player games, but
their complete desktop task persistence currently requires a native scenario
owner. Ordinary game saves omit script progress; their restored scripts stay Ready
until explicitly started again. The controls label that limitation. Hotseat step tasks and player-step replay remain unsupported and explicitly
guarded. A version 2 image is rejected by recording loads even when the archived
task is Ready. The existing coroutine launcher and version 1 scenario saves retain
their prior workflows. Browser delivery remains deferred.
