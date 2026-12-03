# Native hotseat engine owner: OC2HOT01–12

This format persists `NativeHotseatOwnerState` at supported input and event boundaries. It retains
the complete local roster independently of N04's temporary single-actor human
mask. This is the engine component of a desktop save, not the enclosing file
transaction, resource archive, timer deadline or task checkpoint. Other suspended
mechanics, concealed handoffs and mode-adapted single-player fallback
require additional profiles. Classic scenario events may coexist with explicitly
selected custom rules: the world block retains event definitions/runtime state,
and the gameplay archive retains rule sources. Version 4 adds native packages and
declared scenario variables. Version 5 adds enabled scenario authority at authenticated
input or private scenario choices. Version 6 adds host-owned turn-entry event choices. Version 7 retains nonzero shared rate holds.
No Lua VM stack
or executable delegate is stored.

## Envelope

All integers are little endian. Eight ASCII bytes `OC2HOT01`, `OC2HOT02` or `OC2HOT03` precede five blocks,
each an i32 byte count followed by exactly that many bytes. A final SHA-256 covers
all preceding bytes. Unknown versions, trailing bytes, negative or excessive
lengths and checksum failures are invalid.

| Block | Contents | Maximum bytes |
| --- | --- | --- |
| World | OC2WLD01/OC2WLD02 process/world | `NativeWorldCodec.MaximumBytes` |
| Gameplay RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Presentation RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Gameplay sources | Archive below | 16 MiB + 64 × (16,384 + 12) + 8 |
| Metadata | Fields below | 64 MiB |

The version 1–3 limit is the sum of the block limits plus 60 bytes. Decode validates
outer/world integrity, RNG state, gameplay source resolution and metadata without
creating a runtime, opening paths, executing rules or granting player access.
Full world schema and live rule-binding checks run when staging restoration.
The default RNG replay limit is one million draws and can be explicitly raised.
Decoded values own their storage.

## Gameplay source archive

The manifest is an i32 byte count followed by source bytes. An i32 resource count
(0–64) follows, then for each resource, in retained order: path, identity and an
i32 byte count followed by source bytes. Text uses the UTF-16 encoding below but
is limited to 4,096 units per path/identity. Manifest plus resource data is limited
to 16 MiB. Paths are resolver keys, never filesystem authority. `GameplayArchive`
requires valid relative paths, unique declared resources, no missing or unused
resources, and the selected gameplay definitions. Exact source bytes survive.

## Metadata field order

Shared types use the frozen [OC2OWN01 field schema](native-owner-state-schema.json)
and its [primitive encodings](native-owner-state-format.md#metadata), including
presence flags, UTF-16 text, list budgets and closed report/command unions. All
fields below are required unless explicitly nullable. No reflection or CLR type
activation participates. Existing OC2OWN versions are unchanged.

1. `SinglePlayerOwnerState` wire record: frontend identity, counters, terminal
   player commands, queued updates, effect cursors, private notices, prepared city
   and advisor reports. Its **encoding** is reused; hotseat validates histories
   and reports against the retained roster rather than one participant.
2. Participant list: i32 count; each entry is `ParticipantId` (u64) followed by
   `CivilizationSlot` (u8). Network connections are forbidden and not encoded.
3. Terminal host-command list: i32 count; each entry contains notice-recipient
   `ParticipantId`, `CommandRequest`, `CommandDescriptor`, then `CommandUpdate`.
   Only the exact private hotseat-round and hotseat-load descriptors are admitted.
4. `ClassicFileSnapshot`: source-selection scratch, starts/layout/cursor and
   opaque classic records/map/event bytes. These are retained for later HOT export.
5. Input-handled bool, explicit-advance bool, admitted civilization (i32).
6. Round: completed-round count (i64), next civilization (i32), civilization
   (i32), nullable saved actor byte (u8 presence, then u8), human-moved bool,
   fallback bool, timed-human bool, failure string, `HumanMovementInputState`.
7. Initial `GameRuleIdentity`, then live `GameRuleIdentity`.
8. `PreferenceSnapshot`.
9. Starting-notice list: i32 count, then i32 `StartingNotice` values (0 = too many
   cities; 1 = too many units).
10. Retired-round list: i32 count, then `CommandId` u64 values.
11. Retained call-scope string.
12. `HumanMovementView`: cursor `MapPoint` (two i32 values), then nullable
    `CitySlot` (u8 presence, then u16). This external view is distinct from the
    human-input phase's retained view.

Input must describe the frontend observer, with next civilization equal to the
observer plus one, no fallback and no failure. The roster has 1–8 unique local
participants and civilizations. Identities precede their next-allocation counters.
Terminal histories have unique correlations, no live interactions and valid actor
seats. Queue deliveries retain private-recipient checks; foreign commands cannot
deliver results or effects. Effect cursors refer to visible player commands.
Retired IDs reference retained host commands. Report observations belong to roster
members and the saved runtime/session/revision. Both rule identities match the
archived bundle; full live-rule identity is checked during restoration.

Checksums establish integrity, not authentication. Restoration initially creates
an inactive saved frontend grant. The saved player must accept the private access
prompt and supply any stored password before receiving a capability or view.
External view/timer restoration precedes that acceptance; a still-active timed
human phase resumes afterward. Failed candidates leave the running game intact.

## Exact submission cursor: OC2HOT02

Captures without automation bindings use version 2. Its metadata appends one required little-endian u64
`FrontendSubmissionCursor` after the view. All earlier fields and block limits
are unchanged. The cursor is less than the next command counter and is at least
every retained command ID owned by that frontend controller. If it identifies a
retained command, that command must belong to the frontend. Controller identity,
participant, civilization and player access must agree. Host commands and other
players' commands cannot supply the cursor. Zero is valid for an unused binding.

Capture preserves the actual lease cursor, including rejected submissions and
accepted commands whose results have been retired. Restore installs it in the
inactive saved lease; authentication activates that same lease without resetting
the cursor or allocating a replacement controller. New submissions still use the
saved global command counter.

Version 1 remains readable and byte-stable on decode/re-encode. It contains no
cursor, so restoration uses the greatest retained command ID for the saved
frontend controller, or zero when none survives. Rejected and retired submissions
cannot be recovered from old files. Capturing a restored version 1 game upgrades
to version 2 and preserves its then-current cursor. This compatibility rule does
not make legacy files suitable as exact task checkpoints. Full hotseat task
persistence remains a separate owner profile.

## Current-seat automation and private dialogs: OC2HOT03

A capture with one or more automation bindings uses version 3. The host supplies
an exhaustive list of the active current-seat player automation identities;
extra controllers, duplicates, changed scope, foreign seats and revoked bindings
reject. The frontend and all listed bindings retain exact submission cursors.
The owner may be at settled human input or one admitted player-authored dialog
boundary. Other unfinished mechanics, owner rounds, scenario authority and private
handoffs require additional profiles. No interpreter or script source is stored.

Version 3 keeps the version 1 metadata prefix through `HumanMovementView`. In
place of the version 2 cursor suffix it appends the exact player extension used
by [OC2OWN04](native-owner-state-format.md): frontend cursor, automation list,
then optional pending player dialog. The list contains 1–128 bindings ordered by
controller ID. Each entry stores its identity, cursor, queued updates, delivered
effect cursors and bounded production-event queue (including its dropped count).
All automation identities belong to the frontend runtime/session/participant/
observer, have Automation kind and Player access, and precede the next controller
counter. Cursors are unique when nonzero, cover their retained owned commands,
and cannot identify another controller's command. Private deliveries and effect
cursors remain limited to visible player commands; all existing queue budgets
and command/interaction checks apply. Versions 1 and 2 are unchanged.

The optional dialog retains its actor, request, descriptor, current update,
accepted input, started flag and capture clock. Supported states are queued begin,
queued cancellation, awaiting a private choice, or an already accepted choice,
text, cancellation or timeout. The declaring controller must be in the automation
list. The same player-dialog schema, default/text rules, recipient checks and
accepted-input validation as OC2OWN04 apply. It is separate from terminal command
history. Capture includes it without executing a transition or draining delivery.

`PlayerAuthorizations` exposes only inert identities. `RestoreNativeOwner` requires
exact host approval of that list before loading resources or constructing the
candidate. Restoration installs the frontend and automation grants inactive.
No player capability is returned before the saved player's normal password check.
After authentication, the host claims each saved automation exactly once with
`RestorePlayerBinding`, reconciles its task, then installs/pumps the candidate.
Fresh binding, wrong scope, duplicate claiming and temporary foreign decision
access cannot recover those grants.

Authentication rebases a still-live dialog's remaining timeout into the current
clock domain and adjusts its queued deliveries without changing gameplay revision.
File loading, failed passwords and authentication wait do not consume the player's
response window. Already accepted replies retain their input and execute once;
historical withdrawn prompts do not acquire a new deadline. Subsequent N04 handoff
revokes restored player bindings through the ordinary outgoing-seat barrier.

This engine profile does not archive the tasks or create bindings for suspended
seats. Their explicit metadata must join the retained command history in the
complete task owner. Desktop game-only OC2DHT01 files continue to exclude tasks.

## Native scenario packages: OC2HOT04

Version 4 retains the first five blocks and appends a sixth length-prefixed
[content archive](content-archive-format.md) before the checksum, bounded by
`ContentArchiveCodec.MaximumBytes` (320 MiB). The total maximum is the original
five-block maximum plus this limit and four bytes. Versions 1–3 retain their
existing bytes and meaning.

The metadata uses the OC2HOT03 player extension, allowing an empty automation
list while always retaining the exact frontend cursor. After that extension
come the selected scenario ID (required UTF-16 string) and the frozen OC2OWN01
`NativeEventBindingState` encoding: presence flag, source pack identity, source
receipt, ordered event IDs, original binding rule definitions and civilization
names. The package must declare the selected starting world; its gameplay bundle
must equal the engine's gameplay archive, and event IDs/source must match the
selected native catalog. Full world/mode, live-rule and event/media bindings are
validated before restoration can publish a player.

The world already retains exact event records and declared scenario values.
Rebinding preserves record identities, consumed flags, wildcard choices and text;
it does not reinstall fresh definitions or repeat load effects. Declared sounds
resolve through the archived package, never through Classic wave paths.

This profile carries no enabled scenario tasks or scenario authority. A package
with declared tasks may be started only through explicit recovery without those
tasks. Player task archives remain the enclosing host's responsibility, with
the same exhaustive approval and saved-seat authentication as version 3.

## Enabled scenario authority: OC2HOT05

Version 5 retains version 4's six blocks and adds a seventh length-prefixed
`ScenarioCommandStateCodec` component before the checksum, limited to 32 MiB.
The total maximum adds that limit and four bytes to version 4. The component
is empty only before any scenario authority has been issued. The enabled flag is
represented by the envelope version, including before activation and after all
task leases have been revoked. Earlier envelopes keep their original meaning.

After version 4's metadata, append:

1. Activated task list: i32 count (0–32, `ScenarioScripts.MaximumTasks`), ordered
   by ordinal task ID. Each entry is the required UTF-16 task ID, then its
   `ScenarioIdentity`: runtime u64, session u64, controller u64, required UTF-16
   scenario ID and source SHA-256 strings, and API version u32.
2. Interrupted normal-turn participant ID (u64).
3. Temporary private access flag (one byte, 0 or 1).

Activated IDs are unique declared tasks. Their identities match the package's
scenario, exact source and API, belong to this runtime/session and cannot overlap
player controllers. Retain these identities even after revocation and history
retirement; reloading cannot activate a task twice. Every authority in the command
component must match an activated task and its exact declared read/operation grants.
Recipient grants intersect declared civilizations with the retained roster in
civilization order. Component identities, counters, revision and participants
must match the enclosing engine. Player/host/scenario command IDs and submission
cursors cannot claim another owner's history.

The round's input actor matches the interrupted participant. During a private
choice to another human, the frontend instead belongs to that authenticated
recipient and the temporary flag is true. Temporary access has no player automation
bindings or player dialog. Normal input has equal interrupted/displayed participants
and a false flag. Scenario pending/accepted commands retain the existing component's
validation and exact queued input. A player dialog may coexist with terminal scenario
history, but competing pending player/scenario operations are rejected. Scenario
effects and terminal results are never exposed through private player deliveries.

Only `CaptureNativeScenarioOwner` and its explicit player overload produce this
profile. The older capture APIs still reject enabled tasks. No capture occurs during
concealed authentication, an N04 handoff, password change or an unsupported mechanic.
The host must archive every task checkpoint separately; this engine component does
not make a coroutine stack durable. OC2DHT01/02 reject version 5; the complete
[OC2DHT03 profile](desktop-hotseat-save-format.md#scenario-tasks-and-joint-player-state-oc2dht03)
joins explicit task checkpoints. Enabled native autosaves still skip.

`RestoreNativeOwner` requires explicit exact `authorizedScenarios`, even an empty
list before activation. Scenario history is installed before player/host history,
without executing commands. Frontend and task capabilities remain inaccessible
through the owner until the saved displayed player authenticates. The host then
claims each active scenario lease once with `RestoreDeclaredScenarioScript` and
reconciles its task before pumping the candidate. Revoked leases stay revoked.
Authentication rebases remaining scenario deadlines again to exclude file-load
and password wait time, including queued private deliveries. Accepted input stays
accepted and runs once; temporary access subsequently returns to the interrupted
player without starting a new turn or changing simulation actors.

## Pending host round events: OC2HOT06

Version 6 is selected only while an admitted N04 turn-entry event is suspended at
an S02 text, technology or unit-creation decision. It supports all four turn-entry
passes. Pending retirement/outcome reports, other movement/upkeep mechanics,
concealed authentication, handoffs and mode-adapted single-player rounds remain
outside this profile. Ordinary input captures continue to select versions 1–5.

Immediately after the eight-byte magic are two one-byte flags (0 or 1): native
scenario content present, then scenario authority enabled. Enabled authority
requires content. The five common blocks follow, then the content block if its
flag is set and the scenario-command block if authority is enabled. The checksum
covers both flags as well as all blocks. The maximum envelope adds two bytes to
the version 5 maximum; individual block budgets are unchanged.

Metadata fields 5–6 above are replaced by this ordered event record:

1. Nullable normal-turn participant: presence bool, then u64 if present; temporary
   private-access bool. The normal participant may be absent before the first
   handoff or after an AI handoff. Temporary access can also address that normal
   participant when a nested choice returns to them before the round finishes.
2. Pending host command: notice recipient u64, `CommandRequest`, exact private
   hotseat-round `CommandDescriptor`, `CommandUpdate`, nullable `OperationInput`.
   There is no player actor. The accepted input retains its responding actor.
3. Session's nullable admitted civilization (presence bool, then i32).
4. Round: completed-round i64, civilization i32, nullable saved-actor byte,
   failure string and input-handled bool.
5. Turn entry: call string, stage i32, failure string, quit bool, completed bool,
   nullable `ScenarioTriggerOperationState`, nullable `InteractionSpec` for the
   no-humans notice. This profile requires a pending trigger, not that notice or
   a terminal entry. The retained pass must match its call and stage (6–9).

Records and nullable values use the existing OC2OWN primitives. The trigger,
dispatch and accepted-input encodings are the
[round continuation schema](native-owner-round-state-schema.json); creation uses
the bounded OC2CON01 component, and technology/creation retain prepared prompts.
The metadata always includes the OC2HOT03 player extension, allowing zero
automation bindings. Native selection and enabled-authority suffixes follow their
respective flags. For enabled authority the interrupted participant field equals
the event's normal participant, or the displayed frontend if no normal seat
exists; its temporary flag must agree with the event record.

The pending host command is separate from terminal host history and retired IDs.
All other commands must be terminal; a player dialog cannot coexist. A waiting
interaction exactly matches the retained decision and authenticated frontend.
An accepted choice/cancellation has one retained input and no live interaction;
a responding actor must match the displayed participant and a retained frontend
or automation binding. No task cursor may claim this host command. Temporary
private access has no active player automation bindings.

Restoration bypasses session-start, turn-entry and command-admission work. It
restores the owning segment and command before activating any frontend. The
saved displayed player must authenticate even if a reply was already accepted;
the owner cannot pump that reply during the authentication wait. No human timer
starts for the event. Prior effects, allocation, RNG draws and prepared private
information remain retained. Later actions and late one-shot publication resume
once, followed by the ordinary return access and concealed civilization handoff.
Scenario authority still requires explicit approval and a complete enclosing task
archive, exactly as version 5 does.


## Shared rate holds: OC2HOT07

Version 7 is selected when any V02 persistent rate hold is nonzero. It preserves
these owner-wide preferences across native reload and N04 player handoffs,
including holds chosen in a subsequently cancelled rate dialog. Older profiles
remain byte-for-byte unchanged when all three holds are zero.

Immediately after the magic are three one-byte flags (0 or 1): native scenario
content present, scenario authority enabled, and pending host turn-entry event
present. Authority requires content. The five common blocks follow, with optional
content and scenario-command blocks as in versions 5–6. The maximum envelope is
the sum of all block budgets plus 71 bytes. Checksums cover the flags and blocks.

The event flag selects the version 6 replacement for metadata fields 5–6;
otherwise those fields retain the normal input state. Metadata always includes
the version 3 player extension, allowing zero automation bindings and requiring
an exact frontend cursor. Native content and authority fields follow their flags.
Finally, three little-endian signed i32 values store tax, science and luxury
holds, in that order. All-zero values are rejected in this profile; full-width
negative and multiple nonzero values are valid under V02. Unknown flags,
truncated tails, trailing bytes and reinterpretation as an earlier version reject.

Restoration installs the shared holds before restoring command continuations.
Authentication, explicit automation/scenario authorization and private delivery
validation are unchanged. This profile does not add suspended ordinary rate
commands to the supported capture boundaries.


## Ordinary rate decisions: OC2HOT08

Version 8 is selected while a frontend or approved player automation owns an
ordinary `civilization.rates.edit` command. It uses the version 7 envelope and
three flags; the pending host-event flag must be zero. The metadata retains the
normal human-input boundary, exact frontend/player cursors, optional native
content and scenario authority, and three signed holds (zero is allowed here).
A required pending-rate record follows those holds:

1. `CommandActor`, `CommandRequest`, exact rate-edit `CommandDescriptor`,
   `CommandUpdate`, and nullable `OperationInput`, using OC2OWN value encodings.
2. Rate-state presence flag; absent means admitted but not started.
3. If present, the rate state uses the unchanged OC2OWN09 government-child rate
   encoding: during-turn bool, nullable civilization and recipient, three signed
   preference holds, nullable draft, report, menu, government, live tax/science
   baselines and nullable prepared `InteractionSpec`. The draft contains cap,
   preferred and selected rate triples, three signed holds and warning bool.
   The report contains tax, upkeep, science and discovery-turn integers.

A player rate decision requires during-turn false and absent explicit civilization
and recipient. Started decisions retain a draft and prepared prompt without a
deadline. Waiting commands match that prompt exactly; accepted choices belong to
its offered values. Cancellation retains its actual command input. Queued commands
have no prepared state or effects and retain Begin or Cancel. Shared preference
holds match the owner. Actor, cursor, reply and private delivery checks join the
record to the authenticated frontend or an explicitly retained player binding.
Competing round, player-dialog or live scenario commands reject.

Restoration reinstates the original scoped player action and its input-completion
tail, without rerunning preparation or consuming an accepted reply. Authentication
still precedes pumping. The existing live-rate baseline check runs on the next
reply, and cancellation keeps normalization/preview effects and shared holds while
discarding the draft. `PendingPlayerCommand` identifies either frontend or
automation work; `HasPendingAutomationCommand` distinguishes the task-archive
requirement. This profile does not add other player mechanics, hotseat replay or
single-player ordinary rate-command persistence.

## Version 9: edited native event bindings

OC2HOT09 prefixes the existing OC2HOT01–08 discriminator and preserves its flags,
blocks and metadata. It requires native scenario content. Within the native event
binding metadata, append a nonnegative i32 count after CivilizationNames and then
nullable UTF-16 audio resource IDs, as in OC2OWN14. The list must match the current
event IDs (at most 4,096); null explicitly selects classic wave fallback. The
final hash covers both discriminators. The maximum envelope overhead grows by
eight bytes, to 79. The original source receipt remains
mandatory, while edited event IDs may differ from the original catalog. Restoring
validates the selected resources and current event payload before attaching media.
Unedited owners retain their existing layouts. This permits restoring an edited
graph into hotseat; it does not grant editor authority during hotseat play.


## Foreign Minister decisions: OC2HOT10

Version 10 retains the ordinary `civilization.foreign` command owned by the
current authenticated frontend or an approved player automation. It uses the
version 7 envelope flags with the pending host-event flag zero. The normal
human-input metadata, exact player cursors, optional native scenario content and
scenario authority precede the three signed rate holds (zero is permitted).
One required [foreign command record](native-foreign-minister-state-format.md#single-player-command-owners-oc2one11--oc2own15)
follows the holds, using the same encoding as OC2ONE11/OC2OWN15. The OC2HOT09
edited-event prefix may enclose this version without changing those bindings.

Actor, participant, nested mechanic observer and reply authority must agree with
the current normal seat. Competing live player, round and scenario continuations
are rejected. The retained N04 roster is independent of the current human mask;
this profile does not create a temporary other-seat interjection. Concealed
handoffs cannot save. Restoring first presents the saved seat's password gate;
no report, decision or queued input is exposed or advanced before authentication.

Queued Begin/Cancel, unanswered report/meeting prompts and accepted inputs retain
their original identities and effects. Native restoration does not appraise,
repeat permission actions or replay gifts. Completion uses the actual player
input tail, allowing the subsequent normal handoff. `PendingPlayerCommand`
includes this command; `HasPendingAutomationCommand` and `ValidatePlayerTask`
require its retained automation binding when applicable. Desktop resource, timer
and task archives remain the enclosing save's responsibility. Hotseat replay and
other suspended mechanics are separate profiles.

## High Council decisions: OC2HOT11

Version 11 retains the explicit `council.open` command through the
[council continuation format](native-council-state-format.md). It uses version 7
flags with no pending host event, includes exact player cursors and rate holds,
and requires the normal authenticated seat. Restoration conceals the saved prompt
and queued reply until that seat authenticates; approved automation and scenario
bindings retain their existing admission checks. The edited-event prefix remains
available. Earlier layouts are unchanged.

## Human start notices

[OC2TNT01](native-turn-notice-state-format.md) retains F04 invitation, nested council
and tutorial continuations through OC2ONE13/OC2OWN17/OC2HOT12. These versions
resume the existing round before human movement; older layouts are unchanged.
