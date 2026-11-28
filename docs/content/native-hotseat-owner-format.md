# Native hotseat engine owner: OC2HOT01

Version 1 persists the settled human-input `NativeHotseatOwnerState`. It retains
the complete local roster independently of N04's temporary single-actor human
mask. This is the engine component of a desktop save, not the enclosing file
transaction, resource archive, timer deadline or task checkpoint. Suspended
mechanics, handoffs, scenario authority and mode-adapted single-player fallback
require additional profiles. No Lua VM stack or executable delegate is stored.

## Envelope

All integers are little endian. Eight ASCII bytes `OC2HOT01` precede five blocks,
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

The complete limit is the sum of the block limits plus 60 bytes. Decode validates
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
