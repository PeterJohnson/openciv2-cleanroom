# Desktop ordinary single-player save: OC2DSP01

This native desktop container retains an OC2ONE01–OC2ONE07 ordinary engine owner,
the exact classic gameplay text/media resource set, desktop inputs and optional explicitly
selected player-step task metadata. It is distinct from rule-bound classic
continuation capsules and the native-scenario OC2DSK formats. No VM stack,
interpreter, UI control or active device is serialized.

## Envelope

All integers are little endian. Eight ASCII bytes `OC2DSP01` precede:

1. i32 byte count and [OC2ONE](native-single-player-owner-format.md) engine.
2. i32 byte count and [OC2GRC01/02](classic-gameplay-resource-format.md) resources.
3. i32 byte count and optional OC2PLY01 player-task metadata (zero bytes means no
   selected task, at most 128 KiB). Engine player authority without metadata rejects.
4. Boolean: apply classic scenario-text expansion during gameplay.
5. Desktop view: cursor (two i32 coordinates), nullable selected city, nullable
   pending city, nullable paradrop unit, nullable pending spaceship civilization,
   suppress-wonders Boolean, nullable selected unit, city-open Boolean, city-dirty
   Boolean. A nullable field starts with a Boolean presence byte. Cities and the
   selected unit use u16 slot + u32 token; the paradrop unit is u16 and spaceship
   civilization is i32. These are the OC2DSK desktop field encodings.
6. SHA-256 of all preceding bytes.

Booleans are exactly 0 or 1. Component limits are their respective codec limits;
whole-image limit is their sum plus 128 KiB plus 128 bytes. Unknown versions,
invalid flags/counts, trailing bytes and failed component or outer integrity
checks reject. Decode is inert and owns its input storage. Checksums establish
integrity, not permission to execute archived sources.

## Player-step metadata: OC2PLY01

The optional automation launcher owns this independent component:

1. Eight ASCII bytes `OC2PLY01`.
2. i32 byte count and UTF-8 script display name (at most 1,024 bytes).
3. i32 byte count and UTF-8 script source (at most 65,536 bytes).
4. Positive u32 logical state version.
5. Boolean task presence. If present, i32 byte count and
   [OC2PST01/02](player-step-checkpoint-format.md), at most 32,768 bytes.
6. SHA-256 of all preceding bytes.

The component limit is 32,768 + 65,536 + 1,024 + 64 bytes. Invalid UTF-8 rejects.
Source/name/schema admission matches OC2PLAY1. A present task must match the
source hash/schema and the engine's sole ordinary automation identity. A Ready
selection has no task and no engine automation identity. No scenario authority
or scenario task is present. Restoration reconciles the retained engine commands
and exact submission cursor; it runs no Lua until eligible desktop scheduling.
Ready requires Start, paused requires Resume, and terminal state requires an
explicit restart with a fresh lease. Pending accepted replies remain engine work.

## Desktop admission and saving

Generated, loaded and classic-scenario ordinary games freeze the same resource
set before composing live gameplay that native restoration later uses. Manual
native saving captures engine/task state and desktop inputs before opening atomic
replacement. Failed encoding or replacement preserves the preceding file.
Custom rules remain eligible when classic scenario mode or event state is present.
Their exact rule sources, consumed events and supported pending event replies
survive native restore alongside the captured media, without rerunning F06.

A native load needs neither a content folder nor fresh seeds. Rule selection must
match the archived bundle; event resource coverage is validated before installation.
Archived task sources require the automation launcher and explicit user approval,
including Ready selections. Cancellation and failed candidates leave the current
game intact. The frontend follows the retained pending command even if earlier
updates have been drained. No F06 intermediary, setup or new turn runs on restore.

Classic games retain classic Save game plus Save native game. Custom ordinary,
native-loaded and explicit player-step games use native manual saving. Classic
and rule-bound rotating autosaves keep their existing profiles. Native ordinary
replay recording remains unsupported. Hotseat player-step persistence uses its
separate [native hotseat format](native-hotseat-owner-format.md). Browser product
delivery is outside this desktop integration.


An open ordinary rate command uses OC2ONE07 inside the unchanged desktop
container. Frontend commands require no player task archive; automation commands
retain their approved task as usual. The restored desktop follows the saved
pending-command identity into its prepared rate/hold submenu, or consumes its
already accepted reply on the next cooperative advance. Native resaving before
that advance preserves the engine image exactly.


Pending trusted unit creation uses OC2ONE08 for ordinary owners and OC2OWN11 for
native scenarios inside the existing desktop container. PendingPlayerCommand
identifies the saved command and its private contact prompt; accepted inputs
remain queued until the next advance. The desktop Create units scope follows
contact decisions through the normal interaction view. Ordinary file checks cover
queued, waiting and accepted choice/cancel boundaries with exact pre-execution
resaving and once-only completion. Scenario coverage for this operation currently
exercises native engine-envelope restoration and desktop attachment; the optional
scenario desktop file wrapper has separate qualification.
