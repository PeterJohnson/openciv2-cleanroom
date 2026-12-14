# Full-session replay files, versions 1–27

`SinglePlayerReplayCodec` stores one generated/loaded owner's input journal and
an initialization manifest. This is a native project format, separate from the
classic file formats and the Alder Valley `LocalReplayCodec` formats. It contains
no Lua VM state or serialized world. The decoder has no file or execution access.
The digest detects damage; it does not authenticate the author or authorize play.

The desktop-generated/1 capsule below supplies initialization capture, isolated
reconstruction and launcher integration for generated presets. The desktop-loaded/1
profile below covers ordinary single-player saves. The replacement sequence below
contains accepted owners from these profiles. The native scenario owner profile
below adds engine-checkpoint initialization and scenario authority/inputs; its desktop
envelope joins recording controls and captured resources. Task-status presentation remains open. The generic codec does not establish that a manifest
is complete. A replay owner must support the exact profile, verify its engine and selected input identities,
reconstruct initialization with the declared parameters, and compare the initial
execution audit before applying any recorded input. Unknown profiles cannot be
run by guessing their meaning. Recorded save names are opaque labels, never
permission to open the corresponding path on the replay machine.

## Encoding and limits

All numbers use fixed-width little-endian encoding. `u8/u16/u32/u64` are unsigned;
`i32` is signed two's complement. `bool` is one byte, exactly 0 or 1. `id` is a
nonzero u64. `hash` is 32 raw SHA-256 bytes, exposed as 64 lowercase hex characters.
`text` is an i32 code-unit count followed by that many u16 UTF-16 code units,
with no terminator or normalization. This deliberately preserves NUL and lone
surrogates in rejected command requests. A text value is at most 65,536 code units.
`optional(T)` is a bool followed by T only when true. `list(T)` is a nonnegative
i32 count followed by its ordered elements. Negative lengths/counts are invalid.

The envelope consists of:

1. Eight ASCII bytes `OC2REPLY`.
2. u32 version, 1 through 41. Version 41 adds a u32 base version (2–40).
   Base versions 7–40 then store a bool
   indicating whether boundaries include the scenario authority audit.
3. i32 manifest byte length, followed by the manifest bytes.
4. Tape bytes.
5. SHA-256 of all preceding bytes, including magic, version and manifest length.

The manifest is at most 4 MiB, the tape at most 64 MiB, and the envelope at most
68 MiB + 49 bytes (48 for versions 1–6). A tape has at most 65,536 frames. Files,
parameters and command arguments each have at most 256 entries. The reader bounds lengths before
allocation and rejects unknown discriminants, invalid enums, truncation, digest
mismatch and trailing bytes. The writer enforces its byte budget while appending;
there is no intermediate JSON expansion or 16 MiB JSON parser restriction.
The tape also uses the live recorder's conservative 64 MiB retained-value budget:
1,024 per frame, 128 per command argument, and 32 plus twice the UTF-8 byte count
for each input/receipt/argument text. Encoding and decoding enforce this additional
limit to bound object amplification. UTF-8 here is accounting only; stored text
remains exact UTF-16 code units.

## Initialization manifest

Fields, in order:

| Field | Encoding |
| --- | --- |
| Profile | text |
| Exact implementation identity | hash |
| Selected input resources | list(resource) |
| Scalar setup parameters | list(named value) |

A resource contains name (text), byte length (u64, at most `long.MaxValue`) and
content hash. Names and parameter keys are nonempty ASCII letters/digits or
`._-/`, at most 256 characters. Each list has unique names, sorted ordinally.
Encode canonicalizes ordering; decode rejects noncanonical ordering. Profile names
use the same alphabet and end in `/` followed by a positive decimal version with
no leading zero. Parameter values admit only integer, boolean or text. Profiles
can require canonical decimal text for full-width seeds and other large integers.

The tape's initialization hash is SHA-256 of these exact canonical manifest
bytes. Changing the profile, implementation identity, file name, length, hash or
parameter changes this identity. Identity binding is checked by both encode and
decode. The owner profile must separately define which files and parameters are
required, including absence where significant, and verify actual resource bytes.

## Tape and execution boundaries

The tape contains initialization hash, script hash, initial boundary and
list(frame), in that order. In version 1 a frame contains one input then its
resulting boundary. Version 2 prefixes each frame with `optional(view)`: cursor X
and Y (two i32 values), then `optional(city target)` with u16 slot and u32 token.
View metadata is a snapshot taken **before** the input executes. It preserves
stale selections and exact coordinates; it grants no city authority. The encoder
uses version 2 when any frame has view metadata and otherwise retains version 1.
Version 3 uses the same optional-view prefix and adds compact advance runs below;
the encoder selects it whenever a run is present.
Version 4 adds one effective-rule hash immediately after the script hash and uses
the version-3 frame encoding, including optional views and advance runs. Current
generated/loaded owners capture version 4 or 5. The hash covers the versioned
`GameRuleIdentity`: target, selected bundle ID/revision/mode, semantic gameplay and
behavior hashes, resolved binding hash and normalized installed-rule hash. These
identities use canonical JSON envelopes in `GameRuleIdentityContent`; ordered
arrays, IDs and installed rule names remain significant. Hashing does not execute
conditions or hooks and does not draw RNG values. Hook identity is not yet admitted.

The current owner rejects a missing or mismatched effective-rule hash before
attaching a recorder or replaying any input. Historical versions 1–3 remain
decodable/re-encodable for inspection; their missing rule identity is not inferred
from nearby files or silently upgraded for execution. Exact source resources and
engine identity remain the initialization profile's separate responsibility.
Version 5 retains version 4's rule identity and adds a Boolean immediately after
every Save input's tag: true selects `SaveContinuation`, false selects the explicit
classic export. It is selected when any save writes a rule continuation capsule.
All save records in versions 1–4 mean classic exports. The attempted-output hash
always covers actual external bytes, including the entire capsule for a custom
save; replay cannot substitute its inner classic image. A version-5 writer requires
effective rule identity even for a failed save.
A boundary has this fixed 148-byte layout:

| Field | Encoding |
| --- | --- |
| Session | id |
| Observer civilization | u8 |
| Observation revision | u64 |
| Next command, interaction, controller | three ids |
| Gameplay RNG, presentation RNG, command audit | three hashes |
| Ready, needs input, stopped | three bools |
| Completed rounds | u64, at most `long.MaxValue` |

The runtime restores the view through an explicit trusted host adapter before
replaying each input, verifies the restored value, and includes it in frame equality.
A tape with views requires a view on every frame and a matching adapter; the runner
rejects missing/mixed context before executing inputs. Version 1 needs no adapter.
Capture runs on the serialized owner lane and must be a pure read. A throwing/null
capture invalidates recording without interrupting the gameplay input. The desktop
owner binds this port to its actual presentation cursor and selected city, because
human movement/unit/diplomacy callbacks read those values. Internal presentation
changes during a step still run normally after the pre-input state is restored.
View state does not make external storage, media or other services deterministic;
the initialization profile must still supply those dependencies.

These are execution audits, not a complete world-state checksum. The current
command audit excludes typed power-history/city-report bodies; the owner remains
responsible for deterministic external services. The journal records already
observed deadlines as timeout inputs, so replay does not use wall-clock timing.

Inputs begin with one u8 discriminant:

| Tag | Input | Fields after tag |
| --- | --- | --- |
| 0 | Command | optional(controller id), step |
| 1 | Bind | controller id, controller kind |
| 2 | Revoke | controller id |
| 3 | Save | version 5: continuation bool; then path text, save status, optional(attempted-output hash) |
| 4 | Stop | none |
| 5 | Advance run (versions 3–7) | positive i32 count, audit hash |

A controller is required for submit/reply/text reply/cancel and absent for
advance/timeout/retire. Save status is u8: 0 Success, 1 Output. Attempted-output
hash records bytes sent to the actual save output even when completion failed.
No file contents are embedded in the manifest or save input.

### Compact cooperative advances

Desktop capture groups consecutive owner advances only while their pre-input view
is equal. A run contains 1–65,536 actual advances; all runs together contain at most
16,777,216 advances. The frame count and retained-memory budgets remain unchanged.
Other inputs and changed views end a run, and a full run starts another. The generic
owner API opts in with `compactAdvances`; uncompressed recordings remain supported.

The run's audit is an ordered SHA-256 chain. Each link hashes the eight ASCII bytes
`OC2ADV03`, the previous link's 32 raw digest bytes (all zero for the first link),
the exact optional pre-input view, the original advance step including its tag,
and its full resulting 148-byte execution boundary. The frame retains the final
boundary as well. Intermediate status, effects, interaction identity, revision,
RNG positions and command audits therefore remain covered even when the last
boundary alone would not reveal a difference. No input or gameplay step is skipped.

Replay performs the recorded number of actual owner advances, restores and verifies
the same view before each call, drains controller updates between calls, and compares
the resulting count, complete chained audit and final boundary. Runs must have the
canonical grouping produced by compact capture; uncompressed versions 1/2 use their
original frame-by-frame path. Per-run and aggregate limits reject before playback.
Exhausting capture limits invalidates export without stopping ordinary gameplay;
the diagnostic identifies the failed budget.

## Steps and request values

A step starts with one u8 tag:

| Tag | Step | Fields after tag |
| --- | --- | --- |
| 0 | Submit | controller kind, name text, list(named value), command id, status, code text |
| 1 | Reply | controller kind, interaction u64, choice i32, receipt |
| 2 | Text reply | controller kind, interaction u64, choice i32, text, receipt |
| 3 | Cancel | controller kind, command u64, receipt |
| 4 | Advance | command id, status, code text, optional(interaction id), nonnegative effect count i32 |
| 5 | Timeout | interaction id |
| 6 | Retire | command id |

A receipt is accepted bool, then code text. Reply/cancel identities permit zero
because failed input must also replay. Legacy local save/load steps are forbidden.
Controller kind is u8: 0 Frontend, 1 Automation, 2 Scripted, 3 EnginePolicy.
Command status is u8: 0 Rejected, 1 Pending, 2 AwaitingInteraction, 3 Completed,
4 Cancelled, 5 Failed. These assignments are frozen for this format version;
changing the public enum values requires an explicit adapter or format version.

A named value is name text, value tag u8, then payload:

| Tag | Value | Payload |
| --- | --- | --- |
| 0 | Integer | i32 |
| 1 | Boolean | bool |
| 2 | Text | text |
| 3 | Civilization | u8 slot |
| 4 | Unit | u16 slot, u32 token |
| 5 | City | u16 slot, u32 token |

Request argument order, duplicates, invalid target slots and zero tokens remain
intact. The codec validates representation and resource bounds; the session
validates gameplay requests and reproduces their receipts and effects.


## Desktop generated capsule

The optional desktop launcher uses a separate native `OC2CAPS1` envelope for the
`desktop-generated/1` initialization profile. All integers are little-endian:

| Field | Encoding |
| --- | --- |
| Magic | 8 ASCII bytes `OC2CAPS1` |
| Document length | nonnegative i32, bounded by `SinglePlayerReplayCodec.MaximumBytes` |
| Document | exact full-session document bytes defined above |
| Resources | raw blobs in the canonical manifest's ordinal file-name order, with its declared lengths |
| Integrity | SHA-256 of all preceding capsule bytes |

The capsule is at most 144 MiB plus `ClassicCouncilVideos.MaximumBytes + 4`.
There are at most 128 resources totaling 64 MiB plus that same movie allowance;
each text input is at most 4 MiB and each storage input at most 32 MiB. The reader
checks the outer digest, bounded document, canonical manifest, all resource lengths
and the aggregate payload length before allocating resource arrays. It verifies
each resource hash. No compression, directory records, executable payload loading
or archive extraction is involved. Hashes detect damage; they do not authenticate
a recording. Unknown resources or parameters are rejected by the profile.

`content/` resources permit only `RULES.TXT`, `LABELS.TXT`, `CITY.TXT`,
`CITYPREF.TXT`, and `GAME.TXT`. Missing files stay absent. These selected inputs
are frozen before actual preset setup and copied only to an owned temporary
content directory. `storage/NNNN` resources map through `storage-name/NNNN` text
parameters to initial `CIV2.DAT`, `HALLFAME.DAT` and root-level `.SAV` leaves.
Names preserve spelling and reject ambiguous ASCII-case aliases. Existing saves
are retained because backup rotation consumes their presence and bytes.

Scalar parameters bind canonical unsigned-decimal `seed` text, integer `size`,
`difficulty`, `opponents`, `barbarians`, `tribe`, Boolean `flat`, absolute text
`storage-root` and optional text `leader`. The real generated-preset setup applies
the same validation as ordinary startup. The engine identity binds profile, runtime,
runtime identifier, cultures, loaded implementation assembly MVIDs and build/source
identities. This profile intentionally rejects different builds/runtimes.

Recording serves frozen storage reads and forwards native writes, removals and
renames, retaining their results in bounded shadow storage. Failure, unexpected
results or undeclared paths invalidate export without hiding the native result.
Replay treats `storage-root` as a logical identity only; it never creates or opens
that directory. All replay storage stays in memory, including autosaves, preferences
and Hall updates. A separate in-memory export produces the final classic save.
Only the user's explicit output path is written, using a new-file atomic rename.
Replay applies recorded inputs and timeout decisions without loading the script.

Capture occurs after task disposal and before owner disposal, and requires settled
commands and dialogs. A busy close, exceeded limit or failed recording produces an
explicit error, not a partial successful capsule. This profile supports one initial
generated preset; graphical/custom/premade setup, replacement owners and arbitrary
external I/O failure timelines are not yet captured by this profile. The existing
Alder Valley replay format remains separate.


## Desktop explicit rule profiles

`desktop-generated/2`, `desktop-loaded/2` and `desktop-setup/2` extend their `/1`
profiles with an explicit frozen gameplay selection. They use the same capsule
budgets and engine checks. Required `gameplay/manifest` contains exact manifest
bytes. Every declared component/behavior path maps to `gameplay/HASH`, where HASH
is lowercase SHA-256 of the strict UTF-8 relative path. The matching text parameter
`gameplay-source/HASH` retains that source's original backing identity as metadata.
Only manifest-declared sources are admitted; unused resources/parameters, missing
sources, changed inner hashes and unsupported hooks reject without fallback.

The selected sources bind before the real generated/loaded owner starts. A loaded
`.oc2save` supplies its captured bundle; an external selection must agree with it.
The `/1` loaded profile cannot admit a rule continuation. Initial storage capture
also permits root-level `.oc2save` leaves for autosave rotation. Replay reads only
captured bytes and never accesses original source paths. Custom final output is a
rule continuation; use an `.oc2save` output filename. Classic output remains `.SAV`.
These profiles preserve the ordinary scenario/event exclusions and fresh load-seed
semantics of the [rule continuation format](content/rule-continuation-format.md).

## Desktop ordinary media profiles

New recordings use `desktop-generated/3`, `desktop-loaded/3` or `desktop-setup/3`.
The earlier profiles remain readable under their existing engine-identity checks.
Version 3 adds absolute text parameters `startup-home` and `startup-source`, a
Boolean `captured-rules`, and required resource `media/ordinary`. When the Boolean
is true, the explicit rule archive and backing-identity parameters described above
are required. Otherwise gameplay resources/parameters are forbidden.

The startup paths preserve real F03/F06 lookup context and editor destinations
while recording. A frozen input adapter supplies only allowlisted classic text
and the selected save. Playback treats these paths as identities: it never opens
or recreates them. The source/home relationship must agree with `load-location`
(or be identical for generated/setup profiles). Premade map bytes still use a
fixed private temporary file; game outputs remain in memory during replay.

`media/ordinary` is bounded to 64 MiB plus `ClassicCouncilVideos.MaximumBytes + 4`,
within the same expanded aggregate input budget. Its little-endian layout is eight ASCII bytes `OC2OMD01`, i32 resource
image length, an `OC2GRC01/02/03` classic gameplay-resource image, then the sound
publication list defined for OC2ENV02 below. The list's i32 count can be zero;
otherwise the same sorted, unique, captured-path and destination-membership
rules apply. The resource image retains the initial text context and the first
bytes or absence for every wave path observed across resource publications.
Successful sound replacements add ordered alias observations; exact output bytes
come from the audited UnitSound frames. Capture requires every successful frame
to have its matching publication. Replay applies it at that frame and rejects
missing, mismatched or unused publications. Truncation, unknown paths, excessive
counts and trailing bytes reject. The enclosing capsule hashes this resource.

These profiles admit S04 sound writes while preserving real selected directories
and reproducing media changes without filesystem access during replay. They keep
the ordinary loaded-save scenario/alternative exclusions. Native ordinary-owner
checkpoint recording remains separate work. Sound previews are presentation-only
and add no gameplay frames; accepted replacements use the existing UnitSound input.

## Desktop ordinary loaded-save profile

`desktop-loaded/1` uses the same `OC2CAPS1` capsule, document, identity checks,
storage model and limits. The native launch form is `--game loaded --classic-content
HOME --load-save SAVE [--seed N]`; the optional launcher accepts `--record TRACE`
before those options. Without recording, this launch form invokes the ordinary
loader with its usual supported content. Recording/replay restrict this initial
profile to ordinary single-player `.SAV` inputs without scenario status or loaded
events. Full scenario loading remains available without recording.

The manifest retains common `seed` and `storage-root` parameters, plus text
`load-name` and `load-location`. It requires the selected save blob `save/source`
(up to 32 MiB). `content/` contains the same five allowlisted text leaves from home;
`scenario/` may contain those leaves from the save's own directory when different.
Absence preserves normal F03/F06 fallback and selected-file precedence. The loader
reads only these private copies, then performs actual F06 cleanup/completion and
resumes the human/AI session. Recording begins before the first load-completion
command or auxiliary controller binding, so those inputs are part of the tape.

`load-name` is one `.SAV` leaf, at most 255 code units, without `/`, `\`, `:`,
NUL or `.SCN` (ASCII-insensitive). `load-location` is `home`, `outside`, or
`home/` followed by relative directory components. Relative locations are at most
1,024 code units and 32 components, with no empty, `.` or `..` components, backslash,
colon, NUL or `.SCN`. Materialization creates only directories under its owned
root. `home` uses the home directory itself; `outside` uses a sibling; nested
locations preserve F06's relative-subdirectory relationship. `scenario/` resources
are forbidden for `home`. Arbitrary resource keys never become extraction paths.

F06 examines the whole selected path for `.SCN` when choosing alternatives.
Recording rejects those paths, and rejects scenario status or event state before
load completion. This avoids silently omitting scenario alternatives, events and
media; their complete capture is still open. Existing storage, private view state,
settled-close requirements and new-output protection retain the generated profile's
contracts. Replay neither reads the original save/content paths nor runs Lua.


## Desktop graphical setup profile

`desktop-setup/1` extends the same capsule with required `setup/choices` (at most
4 MiB). Common parameters remain `seed` and `storage-root`; text `setup-kind` is
exactly `random`, `custom` or `premade`. Only `premade` admits and requires
`map/source` (at most 32 MiB). It is materialized as one fixed private raw-map file;
no recorded map pathname is interpreted during replay. Text and storage inputs
retain the generated-preset profile's allowlist and budgets.

The transcript starts with eight ASCII bytes `OC2SETU1`, then i32 step count
(0–4096), then steps without trailing bytes. All integers are little-endian.
Text is i32 UTF-16 code-unit count followed by exact u16 units, bounded to 16,384
units per value. Each step begins with a u8 tag:

| Tag | Remaining fields |
| --- | --- |
| 0 | 32-byte question digest; i32 choice; fields map; checks map |
| 1 | u32 premade resource-pattern clock value |

Each map starts with an i32 count (0–32); fields contain key text/value text pairs
and checks contain key text/bool pairs. Boolean bytes are exactly 0 or 1. Duplicate
keys, invalid counts/tags/flags, truncation and trailing bytes are rejected.
Capture writes maps in ordinal key order. Exact reply strings and signed choices
preserve rejected custom sizes, Back and cancelled title edits. The replay checks
field/check IDs and admitted choice IDs against the actual regenerated prompt.
Missing, wrong-kind or unused transcript steps fail before gameplay replay.

Question digests are SHA-256 of a bounded canonical image: ID/title/description
texts, selected i32, cancel-label text; options and actions as i32 array counts
(-1 for null) followed by each option's i32 ID and label text; fields as count then
ID/label/default texts, presence bool and optional i32 maximum length; checks as
count then ID/label text and default bool. Null fields/checks equal empty arrays.
Option/action arrays admit at most 256 entries, fields/checks at most 32, and the
whole image at most 256 KiB. The digest detects changed setup flow, including
changed defaults or labels, before supplying a recorded reply.

The actual `GeneratedGameSetup` and F05 factory run for capture and replay.
Capture asks the frontend, and records the existing host clock only if the premade
pattern operation requests it. Replay supplies retained values without frontend
input or clock access, then verifies that every step was consumed. Setup continues
normally if transcript recording exhausts a limit; final export fails explicitly.
No partial transcript is presented as a successful recording.

Use the optional launcher's `--script PATH --record TRACE --game new` to record the
first successful graphical setup or ordinary load. Failed/cancelled attempts release
their private snapshots; a retry captures current inputs and preferences anew.
Replacement controls remain available while recording. Full scenario dependency
capture remains open.

## Desktop replacement sequence (`OC2MULT1`)

A recording with one accepted owner retains its `OC2CAPS1`, `OC2DNR01`, `OC2DHR01` or `OC2DHR02` format. Two or more
accepted owners use this little-endian envelope:

| Field | Encoding |
| --- | --- |
| Magic | eight ASCII bytes `OC2MULT1` |
| Game count | i32, 2–16 |
| Games | for each accepted owner in installation order: i32 byte length, then a complete `OC2CAPS1`, `OC2DNR01`, `OC2DHR01` or `OC2DHR02` capsule |
| Integrity | SHA-256 of every preceding envelope byte |

The entire envelope is limited to 144 MiB. Nested sequences, invalid lengths/counts,
truncation and trailing bytes are rejected. Each embedded capsule retains its
normal engine/profile/input identity checks and limits. Replay executes every
owner's journal from that owner's captured initialization and in-memory storage,
without running producer Lua, and exports only the last owner's final save or
native world comparison image. A
failure in any owner prevents publishing the output file.

The desktop marks acceptance only when a candidate is installed. A failed or
canceled candidate is absent from the sequence and does not discard the previous
owner's recording. The old task stops before its owner capture; the replacement
receives a fresh task binding. Each candidate captures the then-current content,
preferences and storage. This is a sequence of independently reconstructed games,
not persistence of Lua state or an external-filesystem transaction log.

An accepted owner is captured before game disposal; its temporary content is
released after the game and media release their resources. A busy owner, capture
failure or aggregate limit invalidates export without canceling accepted gameplay.
Accumulated capsules are released on recording failure. Successful export requires
all accepted owners to have completed their captures. Scenario resource capture
and arbitrary external I/O failure timelines remain unsupported.


## Version 6 scenario inputs and authority audit

Version 6 preserves the version 5 tape structure and requires effective rule
identity. Each execution boundary appends a required 32-byte scenario audit to
its existing 148 bytes. All boundaries in one tape use the same profile; ordinary
recordings continue emitting their previous version. A scenario advance-run link
uses `OC2ADV06` and its full 180-byte boundary; ordinary `OC2ADV03` links are unchanged.
The normal optional pre-input view and Save continuation Boolean are present in
version 6 as in version 5.

Four input tags extend the existing table. They do not impersonate a player role:

| Tag | Input | Ordered payload |
| --- | --- | --- |
| 6 | Scenario bind | controller id, script hash, u32 API (1), grant, optional(task ID text) |
| 7 | Scenario submit | controller id, request name text, list(named typed values), assigned command id, i32 command status, code text |
| 8 | Scenario cancel | controller id, command u64 (including zero for rejected requests), input receipt |
| 9 | Scenario revoke | controller id |

A grant is i32 read-scope flags (only bits 0–3), a list of operation-name text
(maximum 64, unique names), and a list of recipients (maximum seven, unique
participant IDs). Each recipient is a nonzero u64 participant ID and u8
civilization slot 1–7. Operation/task identities use the existing bounded manifest
name grammar. Execution still checks the actual descriptor/grant set; syntactic
file admission grants no capability. Declared task IDs replay through the real
package activation path, preserving activation-once behavior and saved sources.
Scenario submissions include rejected attempts and their consumed command IDs and
submission cursors. Reads, polling and task implementation details are not inputs.

The scenario audit hashes `OC2SCA01` followed by authority and queued-input state.
Integers use their domain width, list counts are i32, flags are u8, and nullable
strings use the existing UTF-16 count encoding (`-1` for null):

1. Authority-used flag, then controller-sorted distinct scenario leases from the
   live lease table and retained commands. Each stores controller u64, scenario ID
   text, script hash text, API u32, active flag, submission cursor u64, read scope
   i32, ordered operation texts and ordered `(participant u64, civilization u8)` grants.
2. Controller-sorted player leases: controller/participant u64, observer u8,
   kind/access i32 and active flag.
3. The ordinally sorted activated-task ID list.
4. The ready queue in execution order: command u64, input kind i32,
   optional(choice i32), nullable text, optional source actor. The actor stores
   participant u64, civilization u8, controller u64 (zero when absent), access i32
   and peer source u64 (zero when absent).

The command audit retains its existing player encoding. A scenario command
instead encodes the text marker `scenario` and its issuer controller before its
request/status/effects/private interaction fields. Runtime IDs, wall-clock
values, frontend update delivery and UI polling are excluded. Recorded timeout
inputs determine replay timing; an accepted choice remains queued once even if
its issuer or responding controller is subsequently revoked.

## Native scenario engine replay (`OC2NRP01`)

`BeginNativeReplayRecording` captures a supported OC2OWN01/OC2OWN02/OC2OWN03 engine owner,
then records actual player/owner/scenario inputs on the shared runtime lane.
The initial checkpoint may include a pending or accepted scenario decision.
Capture may also end at a pending decision. Disposing the journal stops recording
without disposing, rewinding or advancing the game. Budget exhaustion invalidates
export while admitted gameplay continues. This journal records engine behavior;
it does not reconstruct Lua stacks, task-local output/status or a task checkpoint.

The outer envelope is eight ASCII bytes `OC2NRP01`, i32 owner length plus exact
owner bytes, i32 replay-document length plus exact `OC2REPLY` version 6 (or editor-bearing
versions 7–9 with scenario audits) bytes,
then SHA-256 of all preceding bytes. Component lengths use their existing codec
maxima; the complete limit is their sum plus 48 bytes. Decode checks both component
formats, their binding and outer integrity without executing a game or script.

The exact initialization profile is `native-scenario-owner/1`. It has one file,
`native-owner`, whose length/hash cover the owner bytes; one text parameter,
`services`, whose value is a lowercase SHA-256; and the compiled engine hash.
The trusted host must bind **all** external text, presentation callbacks and
initial host state in the services hash and supply the matching environment.
This engine format does not silently discover external files. Mutable cursor and
selection inputs use the existing explicit view capture/restoration port.

Before staging any candidate, `NativeScenarioReplay.Run` checks the environment
identities, bounded tape and the caller's explicit ordered approval of every new
scenario binding. Initial authority separately uses the owner's existing explicit
approval list. New declared bindings must still match their archived package.
Recorded filenames grant no storage access: any Save input requires a separately
supplied isolated storage provider. Restoration skips F06/S01 and producer Lua;
pure calculation hooks retain their existing fingerprint/binding requirements.
Every recorded receipt, audit and intermediate advance-run result must match.
Failure disposes the isolated candidate. Success detaches the audit recorder and
returns the replayed owner, including any pending engine interaction.

This is the engine replay profile. The desktop envelope below supplies recording and replay resources. See the [hotseat replay evidence](m5-desktop.md#desktop-native-hotseat-replay-capsule)
for the separate local profile. Browser delivery remains deferred.

## Captured native classic text (`OC2TXT01`)

`ClassicTextCapture` freezes each first native lookup and supplies fresh streams
from its owned bytes on subsequent opens. A lookup is the exact ordinal tuple
`(storage working directory, requested directory, requested name)`. This retains
relative-name context without lexically collapsing symlinks, parent traversal or
case aliases. The native resolver selects the file once; the image retains its
resolved classic path. An absent file is a retained result, distinct from an empty
file. A new file appearing later does not replace that captured absence.

`ClassicTextSnapshot.Open` requires an exact declared tuple. It never resolves a
recorded path, reads the filesystem or treats an undeclared request as absence.
It preserves the same native text windows, CRLF conversion, physical seek offsets
(including beyond EOF), unsupported NUL/control-Z behavior and stream closure.
Each returned stream has an independent cursor and owns its backing bytes.

The image contains, in order:

1. Eight ASCII bytes `OC2TXT01`.
2. An i32 resource count (0–128).
3. Resources in ordinal `(working, directory, name)` order. Each has four texts:
   working directory, requested directory, requested name, resolved path. Text is
   i32 UTF-16 code-unit count followed by little-endian u16 units, at most 32,768
   units with no embedded NUL. Then i32 byte count and raw bytes. A count of `-1`
   means absence and requires an empty resolved path. A present resource requires
   a nonempty resolved path; zero bytes is valid.
4. SHA-256 over all preceding bytes.

Duplicate and out-of-order tuples are rejected. Each file is at most 4 MiB; the
sum of encoded resource fields is at most 64 MiB. The complete image is at most
64 MiB plus 44 bytes. Decode validates bounds and integrity before returning owned
resources and never accesses the recorded directories. The digest detects damage,
not authorship or permission.

Capture overflow or an unsuccessful snapshot invalidates export. Uncaptured reads
then use ordinary native I/O, while already frozen lookups stay frozen; a recording
failure does not block otherwise valid gameplay reads. `Capture` rejects the
incomplete recording. This component supplies text dependencies to the enclosing
native scenario replay host; the desktop envelope below joins storage, media, initial desktop state, environment
identity and recording controls. An OC2TXT01 image
alone does not establish a complete scenario recording.


## Desktop native scenario replay (`OC2DNR01`)

The optional desktop launcher accepts `--human --record TRACE`, followed by normal
desktop arguments. Without an explicit game mode it opens setup. Native package
selection and OC2SCN01/OC2DSK01 loads record from the first supported engine owner
checkpoint, before task execution at that boundary. Initial setup before that
checkpoint is represented by the owned image. Classic `.SCN` setup remains outside
this profile. Pending final engine decisions are supported. Recording does not
create or infer a producer Lua task checkpoint.

The desktop uses engine identity `desktop-native-owner/1`, with the existing
compiled-source, assembly, runtime, platform and culture identity calculation.
The inner engine profile remains `native-scenario-owner/1`. Its `services` hash
covers the exact environment bytes below. Text and classic wave lookups freeze
on first access; finalization binds the completed lookup collection without
changing recorded operations or boundaries. Native waves already belong to the
owned content archive. The host has no CD provider or logical music library;
replay preserves those policies and validates wave decoding without audio output.

The envelope contains eight ASCII bytes `OC2DNR01`, i32 OC2NRP01 byte length and
image, i32 OC2ENV01/OC2ENV02/OC2ENV03/OC2ENV04/OC2ENV05/OC2ENV06/OC2ENV07/OC2ENV08 byte length and image, the 32-byte SHA-256 of the final native world
world/process image, then SHA-256 of all preceding bytes. The complete limit is
144 MiB plus `ClassicCouncilVideos.MaximumBytes + 4`. Component codecs retain their own limits. No trailing bytes are allowed.

OC2ENV01 contains these fields in order, with a maximum complete size of 64 MiB:

1. Eight ASCII bytes `OC2ENV01`.
2. Home, working and storage-root identities. Each text is an i32 UTF-16 code-unit
   count followed by little-endian u16 units, at most 32,768 units and no NUL.
3. i32 length and exact OC2TXT01 snapshot.
4. i32 initial storage count, at most 128, followed by ordinal-name-sorted entries:
   name text, i32 byte length and bytes. Each file is at most 32 MiB and must be an
   admitted preference, hall-of-fame, save or continuation leaf. Case aliases reject.
5. i32 classic wave lookup count, at most 128. Each stores working and requested
   path texts, then i32 byte length and bytes; `-1` means absent. Entries are distinct
   and ordinally sorted by working/path. Each wave is at most 64 MiB.
6. Initial cursor x/y i32 values, selected-city presence u8 (0 or 1), and, if
   present, city slot u16 and nonzero entity token u32.

OC2ENV02 uses the same fields with magic `OC2ENV02`, followed by an i32 sound
publication count (1–65,536). Each publication contains its destination text,
an i32 affected-path count (1–128), and ordinally sorted distinct path texts.
The destination must be in that list, and every path must occur in the wave
lookup table with the environment's working identity. The complete environment
still fits 64 MiB, including these lists. Empty publication lists retain OC2ENV01.

These lists record native directory/case/leaf-link resolution at successful S04
sound writes. They contain no output bytes: replay version28's UnitSound input
already owns the selected WAV. Failed outputs contribute no list. Publication
order and destination must match the successful engine inputs, with no unused
list. Replay replaces those in-memory lookup values at each corresponding input;
initial bytes/absences remain independent. Both final capture and playback reject
incomplete publication evidence. Source paths are never consulted during replay.

The storage root must be absolute but grants no filesystem access. Replay supplies
only memory storage and exact captured text/media lookups; it neither reopens nor
recreates source paths. It restores actual gameplay text services and initial
view, replays each accepted engine input, and checks the final world digest.
Manual native continuation saves use the normal recorded status/output-digest
path. Pure owner/task checkpoint capture remains available during recording and
does not itself advance gameplay. Producer task interpreters never execute;
archived pure rule calculations retain their normal verified compiler requirement.

`--replay TRACE --output WORLD` returns OC2WLD01 (or OC2WLD02 with declared scenario values) for this profile. This is a world
comparison artifact, not a task-resumable save. OC2MULT1 accepts both OC2CAPS1 and
OC2DNR01 segments, checks every accepted owner, and emits the last owner's output.
Capture bounds or storage/resource failure invalidate export while gameplay
continues. A failed or cancelled candidate never enters the accepted sequence.

Declared scenario variables participate in native replay audit and final world
identity. Their set operations use ordinary scenario submission frames; no new
producer callback is needed. [The variable contract](content/scenario-variables.md)
defines the versioned world/process extension and unchanged empty-schema images.

## Version 7 host editor inputs

Version 7 is selected for object/mode editor inputs without civilization inputs.
It requires effective
rule identity and retains version 5's optional views, advance runs and Save
continuation flag. The envelope's new scenario-audit bool selects version 6's
boundary extension and scenario input tags; false retains ordinary boundaries.
Versions 1–6 keep their exact layouts and cannot carry editor input tag 10.

Tag 10 stores an accepted or rejected host editor attempt in this order:

| Field | Encoding |
| --- | --- |
| Edit kind | i32, `WorldEditKind` numeric value |
| Numeric value / mode confirmation | i32 |
| Unit target | optional(u16 slot, u32 token) |
| City target | optional(u16 slot, u32 token) |
| Home / copied-buildings source | optional(u16 slot, u32 token) |
| Captured owner | optional(u8 civilization) |
| Receipt | accepted bool, code text |
| Resulting world | hash of exact `NativeWorldRecordCodec.Encode` bytes |

Kinds 0–12 are ToggleMode, UnitVeteran, UnitMovement, UnitDamage, UnitHome,
UnitFortification, UnitCargo, CitySize, CityRemoveWonders, CityClearUnrest,
CityCopyImprovements, CityShields and CityObjective. The codec retains invalid
kind/scalar/target inputs so rejected attempts can replay exactly; admission
belongs to the host. The mode confirmation is 0 or 1 for admitted requests.
The replay owner invokes its separately issued editor port, then compares the
receipt, world digest and normal execution boundary. Neither a journal nor its
hash grants editor authority to a player or scenario client. There is no editor
binding to restore: native saves retain CheatMode/EverCheated and the edited
world while the trusted desktop host reacquires its explicit port.

## Version 8 civilization and turn editor inputs

Version 8 is selected for civilization/turn editor inputs without name edits. It
retains the version-7 envelope, optional scenario audits and object/mode edits.
Versions 1–7 retain their layouts and cannot carry the new input tag 11.

Tag 11 stores, in order: i32 `CivilizationWorldEditKind`, u64 captured inspection
revision, optional(u8 selected civilization), i32 numeric value, optional(u8 other
civilization), then an optional treaty choice record containing seven bools in
Contact/Ceasefire/Peace/Alliance/War/Vendetta/Embassy order. The receipt (accepted
bool and code text) follows, then the resulting world hash and process hash.
These are SHA-256 of the exact `NativeWorldRecordCodec.Encode` and
`NativeProcessCodec.Encode` bytes. Process auditing includes mutable tribe rules,
which the gender operation changes alongside the civilization record.

Kinds 0–11 are Treasury, Treaties, LastContact, Attitude, Reputation,
ClearAudienceRequests, ResetContactClocks, ResearchProgress, ClearResearch,
CopyKnowledge, Gender and Turn. The codec preserves rejected input values and
optional fields; the host validates their allowed combinations, alive civilization
choices, current revision, enabled editing and settled human input. The Turn edit
has no selected civilization. A stale revision rejects before mutation, including
when another editor operation changed the world. Replay executes the trusted host
operation and compares both digests, receipt and ordinary execution boundary.
Native owner continuation already captures the world and process; no privileged
player/scenario binding or editor draft is restored.

## Version 9 civilization names

Version 9 is selected for civilization editor kinds 12 (PrepareNames) or 13
(Names), or any retained attempted edit with a nonnull name payload. Its envelope
and auditing match version 8. Each tag-11 input adds optional name values **after
the optional treaty choices and before the receipt**: a presence bool followed
by leader, plural and adjective text in that order. Text uses the existing UTF-8
length/budget rules; overlong but encodable rejected attempts remain recordable.
Other tag layouts and versions 1–8 are unchanged. Every tag-11 input in a v9 tape
contains the name-presence bool, even when its edit kind is unrelated to names.

PrepareNames admits no name payload and explicitly commits S03's materialization
and title-reset prefix. Names requires the three values and performs preparation
plus accepted text assignment. The host validates all names before mutation;
Cancel is a discarded UI draft and produces no journal input. Both accepted
preparation and text changes retain world/process hashes, so replay audits the
mutable custom-name flags and titles as well as local names. Neither saved owner
state nor replay restores an unaccepted text draft.


## Version 10: trusted technology edits

Version 10 retains the version 9 layout, including its optional scenario-audit
byte and name payloads, and adds owner-input tag 12. The payload is the captured
revision (`u64`), civilization (`u8`), selected advance (`i32`), all-knowledge
flag (`bool`), assigned command ID, command status and admission code. Rejected
scalar inputs are retained unchanged. Versions 1–9 reject tag 12.

The trusted editor port performs admission and queues an ordinary retained
execution record; it does not register an editor command with player or scenario
clients. Advances, private replies and cancellations then use the existing
journal inputs and boundary audits. The journal audits the assigned ID and
receipt as well as every subsequent operation boundary. Terminal native owners
retain the command and its effects. OC2OWN06/OC2ONE03 additionally preserve
unfinished technology edits, and native-scenario replay may begin from a queued
edit, cooperative grant boundary, waiting prompt or accepted reply.


## Version 11: trusted research choice

Version 11 retains the version 10 layout and adds owner-input tag 13. Its payload
is captured revision (`u64`), civilization (`u8`), assigned command ID, command
status and admission code. It retains rejected scalar inputs unchanged; versions
1–10 reject tag 13. The optional scenario-audit byte and civilization-name
payload conventions remain unchanged.

The trusted editor port admits a forced V03 research choice for an alive
civilization. Execution, Help/goal navigation, explicit None and private replies
use the existing command journal and boundary audits. The command is absent from
player/scenario registries. Completed or cancelled command records survive
ordinary and native-scenario owner restoration. OC2ONE04/OC2OWN07 preserve pending
research choices. Native-scenario replay may begin from a queued edit, waiting chooser or nested goal/Help/reference page, or
an accepted reply/cancellation, without repeating earlier recommendation draws.


## Version 12: trusted research completion

Version 12 retains the version 11 layout and adds owner-input tag 14. Its payload
is captured revision (`u64`), civilization (`u8`), assigned command ID, command
status and admission code. Rejected scalar inputs remain unchanged; versions
1–11 reject tag 14. Effective rule identity is required, and the optional scenario
audit and civilization-name payload conventions remain unchanged.

The trusted editor port admits S03's normal V03 completion `(civilization,0)`.
It captures the live research target during execution; absent research invokes
ordinary selection. Grants, nested private decisions, next research and final
government handling run through the owning gameplay graph. Admission receipts,
private replies/cancellation and execution boundaries use the journal's existing
audits. No player or scenario command capability is registered. Completed and
cancelled records survive ordinary and native-scenario owner restoration;
OC2ONE05/OC2OWN08 also preserve unfinished completion commands and their actual
selection, grant and government children. Native-scenario replay may start from
queued/cancelled-before-execution, waiting private choice, or accepted reply and
cancellation boundaries without repeating committed effects.

## Version 13: trusted government selection

Version 13 retains version 12's layout and adds owner-input tag 15. Its payload is
revision u64, civilization u8, command ID, admission status and code, matching the
trusted government-selection request. Rejected raw revision/civilization values
are preserved. Versions 1–12 reject tag 15. Effective rule identity is required;
ordinary and scenario tapes use the existing optional scenario-presence flag.
The earlier civilization-edit optional name-field byte remains present in mixed
tapes, including edits that do not set names.

Replay invokes the separately issued editor port and audits admission, actual
private government/rate replies, city effects, preference-output outcomes and
terminal results. The operation remains absent from player, developer and scenario
registries. Ordinary/scenario terminal native owners resolve the private descriptor
explicitly. Pending government owner records, native restoration of shared hold
preferences and replay starting inside this selection remain separate work.


OC2ONE06/OC2OWN09 now retain pending government selection and its actual rate
child, including prepared menus, accepted input, shared holds and exact frontend
cursors. Native-scenario replay can begin from these boundaries. Shared holds also
survive settled native saves after government or ordinary rate editing, so later
rate adjustments use the same preferences. This engine continuation support does
not itself add a desktop government control or hotseat checkpoint coverage.


## Version 14: scenario parameter edits

Version 14 retains version 13's layout and adds owner-input tag 16. Its payload
is edit kind i32, revision u64, numeric value i32, optional text, input receipt
and resulting native world-record hash. Kind values 0–21 are fixed by
`ScenarioWorldEditKind`; raw kinds, values and optional text are retained even
when admission rejects them. Versions 1–13 reject tag 16. Effective rule identity,
the optional scenario audit and earlier civilization-name fields remain present
in mixed tapes under their existing conventions.

The separately issued editor port applies S03 §7 numeric parameters, names,
objective/victory/special-rule options, owner changes and direct reveal/cover.
Explicit Refresh prepares the calendar year; inspection and painting are read-only.
Replay compares receipts and resulting world hashes, including rejected and stale
drafts. Native owner saves already retain the affected scenario/map/city state;
no new checkpoint layout is required. This input grants no player or scenario
command authority and does not implement scenario-mode/folder creation or export.


## Version 15: classic scenario export

Version 15 adds a scenario-export bool immediately after the rule-continuation
bool in every Save input (tag 3). Both flags set is invalid. The remaining path,
status and optional attempted-byte digest retain their earlier encodings. Other
inputs, the optional scenario audit and mixed civilization name fields retain
version 14 layouts. Effective rule identity is required; versions 1–14 remain
unchanged and cannot reinterpret a version 15 tape.

Replay routes scenario exports through the separately owned, enabled editor
admission and the actual F06 writer with scenario=true. It reproduces retained
knowledge/flag/name preparation, omission of saved events and output failures.
The path remains an opaque label interpreted only by the supplied isolated save
storage. Native replay continues to require that storage when any Save occurs;
recorded paths never authorize writes on the replay machine. Picker cancellation
or a rejected stale desktop selection causes no save input or writer effects.


## Version 16: scenario mode and folder preparation

Version 16 retains version 15 layouts, including both Save flags, and adds owner
input tag 17. Its payload is edit kind i32 (Prepare=0, Folder=1), revision u64,
confirmation bool, optional folder text, input receipt, folder-required bool,
output outcomes, native world-record hash and retained classic file-state hash.
Raw invalid edit kinds and names remain representable for rejected requests.
The outcomes are three optional bools (entry exists, directory created, SOUND
created), optional ReplaySaveStatus and optional attempted-byte hash. Each optional
value starts with a presence bool. Versions 1–15 reject the new input tag.
Effective rule identity, optional scenario audit and mixed name inputs remain
encoded under the existing conventions.

The trusted owner applies S03 §7 preparation, folder creation and mode changes.
First confirmation commits cheat flags before the folder draft; cancellation does
not roll them back. Folder acceptance publishes its directory before SOUND and
F06 output, retaining that prefix on output failure. Replay uses recorded I/O
outcomes with bounded in-memory output and never accesses recorded paths. It
compares the complete newly recorded request/result/outcomes and world/file
hashes, including absent outcomes on rejected or non-I/O operations. Existing
native checkpoints retain the accepted state; unsubmitted UI drafts are discarded.


## Version 17: terrain editor actions

Version 17 retains version 16's layouts and adds owner-input tag 18. Its payload
is kind i32 (Prepare=0, Features=1, Terrain=2), revision u64, position x/y i32,
optional irrigation-chain terrain i32, value i32, input receipt, world-record hash
and classic file-state hash. Null chain terrain chooses the chain's final member
for repeat; explicit choices must belong to the current chain. Feature values use
bits 0–6 for Irrigation, Mine, Road, Railroad, Fortress, Airbase and Pollution.
Terrain values are classic kinds 0–10. Prepare requires value zero. Raw invalid
kinds/values remain representable for rejected requests. Older versions reject
tag 18; mixed Save and civilization-name layouts retain their v16 encodings.

Each accepted action captures its original terrain, applies the selected land
irrigation choice, then stops (Prepare), applies features or accepts a full terrain
choice. Full choice equal to that original leaves the irrigation result intact.
The trusted owner revalidates revision and eligibility before any effects. Replay
compares receipt and world/file metadata, including cleared opaque terrain flags.
Native owners already retain the resulting map, pollution and compatibility data.
Frontend repeat choices are UI preferences, carried explicitly in each command;
unsubmitted drafts are not persisted as engine operations.

## Version 18: trusted unit creation

Version 18 retains version 17's layouts and adds owner-input tag 19. The payload
is the draft revision (`u64`), owner (`u8`), unit type (`i32`), cursor X and Y
(`i32` each), Veteran, ShowObsolete and IgnorePrerequisites (three booleans), then
command ID, command status and result-code text using the existing editor receipt
encodings. Preserve even rejected operands; decoding does not grant authority.
Version 18 keeps the earlier civilization-name and scenario-export presence bytes
in mixed tapes and requires an effective rule identity.

Replay submits through the trusted unit editor port and compares the recorded
admission, command boundary, actual U01/contact advances and replies. Earlier
versions reject tag 19. The input is not a player/scenario command capability.
Native-scenario replay can also start from an OC2OWN11 checkpoint while creation
is queued, waiting on contact or holding an accepted reply. The saved U01 child
resumes without allocating again; the recorded choices complete the retained
operation before Veteran is applied. Ordinary native replay retains its existing
separate support limit.

## Version 19: trusted destruction editing

Version 19 retains version 18's layouts and adds owner-input tag 20. Its payload
is draft revision (`u64`), position-present boolean and optional cursor X/Y
(`i32` each), civilization-present boolean and optional slot (`u8`), followed by
command ID, status and result-code text using the existing editor receipt
encodings. Keep both optional fields independently: rejected submissions may
contain both or neither, and replay must preserve that rejection. Accepted
requests select exactly one cursor or civilization. Effective rule identity is
required; earlier formats reject tag 20.

Replay uses the trusted destruction port, then the ordinary retained lifecycle
advances and private replies. Admission receipts and command/world/process/RNG
boundaries are audited without granting player or scenario authority. Completed
destruction commands restore in native ordinary/scenario owners. Pending native
destruction checkpoints were outside version 19. Replay from a settled initial
owner can execute the complete retained command.

## Version 20: trusted human-control and reveal editing

Version 20 retains version 19's layouts and adds owner-input tag 21:
`kind:i32, revision:u64, civilization:optional(u8), receipt:(bool,text), world:hash`.
Kinds are SetHuman=0, NoHuman=1, CivilizationView=2, RevealAll=3, NormalView=4,
ToggleReveal=5. Only SetHuman/CivilizationView take a civilization. Raw malformed
kinds and slot values can be retained as rejected attempts. Earlier versions
reject the tag, and the effective rule identity remains required.

The hash covers the complete `NativeWorldCodec` world/process image, including
player-active state and exploration/remembered layers. Replay applies the trusted
port, audits receipt/hash and the resulting execution boundary, then follows the
new frontend when control changed. No synthetic Bind input is recorded: the
accepted editor input owns revocation and replacement of all outgoing ordinary
player bindings. Scenario grants remain separate. Retained round state is not
reinitialized; the existing movement continuation consumes a control edit on its
next ordinary pump. View-only changes do not consume that input boundary.


## Version 21: trusted event editing

Version 21 retains version 20's layout and adds owner-input tag 22. Earlier
versions reject this tag. The effective rule identity remains required.
Fields appear in this order:

- Edit: kind:i32, revision:u64, session:u64, event:u64, trigger draft, action
  draft, optional action-kind:i32, optional language:text.
- Result: receipt:(bool,text), session:u64, added-event:u64, open:bool,
  clamp-notice:bool, optional exported:bool.
- External outcomes: CITY answer count:u32 (maximum 256), each (text,bool),
  optional read-succeeded:bool, optional previous-file:(u32 byte count, bytes;
  maximum 16 MiB), optional write-succeeded:bool, optional attempted-output:hash.
- World hash and native-media binding hash.

Optional fields use a presence bool followed by their value. Draft tags are u8.
Trigger tags 0–9 are absent, UnitKilled, CityTaken, Turn, TurnInterval,
Negotiation, ScenarioLoaded, RandomTurn, NoSchism, ReceivedTechnology. Action
tags 0–14 are absent, Text, MoveUnit, CreateUnit, ChangeMoney, PlayWaveFile,
MakeAggression, JustOnce, PlayCdTrack, SuppressWonderMovies, ChangeTerrain,
DestroyCivilization, GiveTechnology, Consumed, NativeSound. Draft fields follow
`Contracts/ScenarioEventEdits.cs` declaration order: integers are i32, booleans
are bool, map points are two i32s, and strings retain exact UTF-16 code units.
City names are optional records containing optional text and an accept-unknown
bool. Lists are optional, with u32 count (maximum 4096) and their ordered items;
text-list elements are optional strings. Move quantity is optional i32.
Malformed values remain representable so rejected requests can be replayed.

Begin acquires a settled editing session whose identity is the published revision.
All trusted host handles share that session. Edits require its latest revision
and session identity. Cancel restores the event backup; Finish may first return
a clamp notice before a later Finish publishes bindings and attempts export.
File/encoding failures are accepted edits with failed output, not a rollback.
Replay supplies recorded CITY answers and file outcomes, never opens a recorded
path, and compares receipts, both hashes and the execution boundary. The media
hash includes the original bindings and draft choices while editing, or the
accepted bindings after closure. Frame budgets account for drafts and old bytes.

## Version 22: trusted technology-rule editing

Version 22 retains version 21's layout and adds owner-input tag 23. Earlier
versions reject this tag. The rule identity binds the initial selection; edits
are subsequent audited inputs. Fields appear in this order:

- Edit: kind:i32, revision:u64, session:u64, row:i32, optional fields record,
  optional name:text, optional language:text.
- Result: receipt:(bool,text), session:u64, open:bool, clamp-notice:bool,
  optional exported:bool, home-backup:bool.
- External outcomes: read count:i32 (maximum two), each path:text,
  succeeded:bool, optional bytes:(i32 count, bytes; maximum 16 MiB).
  Then optional write-succeeded:bool, optional destination:text, optional
  backup:text and optional attempted-output:hash.
- World hash and draft hash.

Optional fields use a presence bool. Kind values 0–4 are Begin, Fields, Rename,
Cancel and Finish. A fields record contains six i32 values: first prerequisite,
second prerequisite, epoch, category, AI value and civilized AI modifier.
Raw enum and integer values remain representable to replay rejected requests.
A successful read with absent bytes denotes a missing file; failed reads remain
separate. Paths are audit values and never grant filesystem authority.

The draft hash covers an i32 row count followed by each row's identity:text,
name:text, Enabled:bool and six-field record. While open it hashes the draft;
after closure it hashes live definitions. The world hash includes live rules.
Begin holds other editors, gameplay and saves. Cancel discards the draft. Finish
first acknowledges any numeric clamp, then a subsequent Finish publishes rules
and attempts file output. Output failure retains accepted rules and closes the
session; the home-backup notice survives failure. Disabled prerequisite cycles
reject before publication and leave the draft available for repair.

Replay supplies recorded reads and publication results through the actual host
port, without opening any recorded path. It compares receipts, external outcomes,
world/draft hashes and the execution boundary. Retained-memory budgets account
for both request text and source bytes. Exact native owner saves preserve edited
live tables; F06 external-rule rebinding is a separate integration boundary.


## Version 23: trusted improvement-rule editing

Version 23 retains version 22's layout and adds owner-input tag 24. The input
uses the technology editor's field order and external-output record, with four
i32 fields: cost, upkeep, prerequisite and expiry. Kind values 0–4 are Begin,
Fields, Rename, Cancel and Finish. The draft hash contains row count:i32 and,
for each row, identity:text, name:text, wonder:bool, editable-expiry:bool and the
four fields. Result, output, world hash and draft hash follow version 22.
First-wonder expiry is preserved; accepted edits remain after export failure.
Retained-memory budgets include the complete improvement input and source bytes.
Technology-only tapes continue to encode as version 22.

## Version 24: trusted unit-rule editing

Version 24 retains version 23's layout and adds owner-input tag 25. Earlier
versions reject it. The unit input stores:

- Edit: kind:i32, revision:u64, session:u64, row:i32, optional fields record,
  optional name:text, optional language:text, optional abilities:(reply:i32,
  flags:u32).
- Result: receipt:(bool,text), session:u64, open:bool, clamp-notice:bool,
  optional rules-exported:bool, optional events-exported:bool,
  renamed-references:i32, home-backup:bool.
- Two version 22 external-output records, RULES first and EVENTS second.
- World hash, draft hash and native-media binding hash.

Kind values 0–5 are Begin, Fields, Rename, Abilities, Cancel and Finish.
The fields record has twelve i32 values: prerequisite, obsolete-by, role,
domain, cost, holds, movement, range, attack, defense, hit points and firepower.
Raw values and rejected shapes remain representable. Ability reply zero accepts
the lower 15 bits and clears retained upper bits; other replies retain the draft.
The draft hash contains count:i32 and each identity:text, name:text, twelve-field
record and full flags:u32. A closed zero-road-multiplier inspection hashes an empty
row list; Begin rejects this invalid division domain.

Finish acknowledges any correction before applying. Changed unit names propagate
through stored event strings in ascending type order, and EVENTS export runs before
live rule publication. RULES export follows. Either output may fail independently;
accepted edits persist. Unchanged native wave filenames retain declared resource
bindings; changed aliased filenames use classic fallback. The media hash uses the
accepted native bindings with no separate event-editor sound-choice draft.

Replay supplies both recorded output streams to the actual trusted port. It opens
no recorded path and compares receipts, file outcomes and all three hashes. Its
retained-memory budget includes both source streams. Improvement-only tapes remain
version 23; unit edits select version 24 when no later input kind is present.

## Version 25: trusted terrain-rule editing

Version 25 retains version 24's layout and adds owner-input tag 26. Earlier
versions reject it. The input uses version 22's edit/result/output order and one
external-output record. Kind values 0–4 are Begin, Fields, Rename, Cancel and
Finish. The optional fields record contains fourteen i32 values in this order:
movement, defense, food, shields, trade, irrigation result, irrigation bonus,
irrigation time, irrigation government, mining result, mining bonus, mining time,
mining government and transformation. Raw values and invalid request shapes remain
representable for replaying rejected requests.

The draft hash stores count:i32 (at most 33), then each row's identity:text,
name:text, base-terrain:bool, selectable:bool and fourteen-field record. All 33
stored rows are included; rows13 and24 are not selectable. Open inspections hash
staged values; closed inspections hash live signed values. Resource-row auxiliary
fields load inert NoResult/zero values. Edits to those drafts are hashed while
open but never publish over live resource work.

Begin holds gameplay, other editors and saving. Raw work-result, transformation
and government choices are validated before narrowing; untouched imported bytes
and transformation=ImproveInPlace remain intact. Finish first acknowledges any
numeric correction, then a subsequent Finish publishes accepted rule definitions
and attempts RULES output. Read, encoding and write failures retain accepted
rules and close the session. No map transformation or city recalculation occurs.

Replay feeds captured reads and publication outcomes to the real trusted port
without opening recorded paths, and compares the receipt, file outcome, world
hash, draft hash and execution boundary. Both codec and live-recorder retention
budgets include the terrain request and file bytes. Tapes containing terrain-rule
inputs select version 25; older input-only tapes retain their existing versions.

## Version 26: trusted tribe-rule editing

Version 26 adds owner-input tag 27; earlier versions reject that tag. The request
contains kind:i32, revision:u64, session:u64, row:i32, optional fields, optional
name text and optional language text. Kinds 0–6 are Begin, Fields,
RenameGovernment, RenameTitle, RenameCommodity, Cancel and Finish. The fields
record contains four raw i32 values: city style, attack, expansion, civilization.
Title rows are government order then male/female. Invalid raw requests remain
representable so their rejection can be replayed.

The result stores the receipt, session:u64, open:bool, CITY outcome:i32,
optional RULES-exported:bool and home-backup:bool. CITY outcomes 0–4 are
NotAttempted, HomeSkipped, Absent, Written and Failed. Next come two version 22
file-output records, RULES then CITY, followed by world/process and draft hashes.
The independent records include captured source bytes, read outcomes, attempted
publication hashes and write outcomes. Replay opens neither external path.

The draft hash contains a tribe count (at most 21), then each row's stable ID,
plural, adjective and four fields; a government count (at most 7), then each ID,
name, male title and female title; and a commodity count (at most 16), then each
ID and name. Counts are i32 and strings use the ordinary text encoding. Open
inspections hash staged values; closed inspections hash current live values.

Begin holds gameplay, saving and other editors. Finish captures CITY mappings,
attempts CITY output, applies the accepted live tables regardless of that output,
then attempts RULES output. Both failures retain accepted edits and release the
hold. The host uses F03's established ASCII comparison profile for CITY; an
unavailable case comparison reports CITY failure rather than inventing a mapping.
Home skips and absent files are distinct outcomes. Session disposal cancels an
open draft. There is no numeric clamp/acknowledgment step for nominal combos.

Both codec and recorder budgets account for both file images and the complete
request/result payload. Ordinary and native scenario replay compare the receipt,
file outcomes, world/process hash, draft hash and execution boundary. Tapes with
tribe commands select version 26; older tapes retain their existing selection.


## Version 27: trusted cosmic-rule editing

Version 27 adds owner-input tag 28; earlier versions reject that tag. The request
stores kind:i32 (Begin=0, Value=1, Cancel=2, Finish=3), revision:u64, session:u64,
optional parameter:i32 (presence bool then value), optional value:i32, and
optional language text. Parameter IDs follow `CosmicRuleParameter`; codecs retain
unknown IDs and full-width values so the host can replay rejected requests.
The result stores the receipt, session:u64, open:bool, optional exported:bool,
and home-backup:bool. One file-output record follows, then world/process and
draft hashes.

The file-output record uses version 22's layout with a maximum of eight reads
for this tag only. Begin captures RULES and DEBUG resource bytes and read failures,
including F03's search/home retries. Finish captures RULES reads, attempted-output
hash and publication outcome. Older rule tags retain their two-read limit.
Replay supplies captured resource bytes/outcomes through the real host port and
never opens external paths. Both codec and recorder budgets include these reads.

The draft hash stores an i32 row count (at most22), then parameter:i32, optional
description text, saved:i32, value:i32, minimum:i32 and maximum:i32 for every row.
Open snapshots include all twenty-two parameters, including unoffered rows whose
description is absent. Closed snapshots contain zero rows. Revision/session/open
state is audited through requests, results and execution boundaries.

Begin acquires the shared gameplay/save/editor hold before resource reads and
releases it on preparation failure. Loaded defaults remain separate from saved
live parameters. Only described rows admit edits, which clamp at S04 bounds.
Finish exports the draft without publishing cosmic values to live rules, then
closes on either success or failure. Home output uses RULES.BAK. Cancel/disposal
discards the open draft. Ordinary and native scenario replay audit receipt,
resource reads, output outcomes/hashes, world/process hash and draft hash.
Tapes with cosmic commands select version27; older tapes retain prior selection.


### Initial accepted graphics in desktop replay

OC2ENV03 uses the OC2ENV02 fields and sound-publication count (which may be zero),
then an i32 length and a nonempty [OC2GFX01](content/classic-asset-archive-format.md)
archive. It stays within the aggregate 64 MiB environment limit. Graphics are
frozen when the initial native checkpoint starts and are bound by the services
hash. Without graphics the encoder retains OC2ENV01/02 exactly. Decode rejects
an empty version3 graphics archive through canonical re-encoding.

Ordinary OC2OMD01 media likewise retains initial graphics through OC2GRC02.
These envelopes retain initial accepted source assets; v29's command frames
below retain subsequent unit imports. Desktop publication journals require each
explicit graphics publication, including an accepted identical import, to match
an accepted frame's output identity in order. General resource refreshes may
retain the current graphics identity but cannot change it; changing it and later
restoring it still invalidates capture. A source archive must match the preceding
accepted graphics. Before the first accepted UNITS import only, source loading
may add UNITS to the initial archive without publishing that read; it cannot
replace or introduce other families. Failed imports do not advance accepted
state. Replay applies owned archives at their command boundaries, verifies the
same source/publication chain and exposes the final accepted graphics after
successful completion. No additional envelope version or duplicate archive
payload is needed. Desktop presentation consumes accepted UNITS archives.

## Version 29: trusted unit-sheet bulk import

Version 29 adds owner-input tag30; earlier versions reject that tag. The request
stores revision:u64, session:u64, row:i32, path:text, confirmed:bool, then optional
image bytes (presence bool, i32 length and bytes, at most4 MiB). The path is a
classic filename/type admission input, not permission to open an external file.
The result stores its receipt and imported:i32. Unknown rows and rejected
requests retain their original values.

A source-read presence bool follows. When present, succeeded:bool is followed
only on success by i32 length and an OC2GFX01 archive. This is the complete
captured archive, including current UNITS state and any other accepted families.
It must contain UNITS and satisfy OC2GFX01's byte/pixel limits. Failure has no
archive bytes. An optional published-archive hash follows (presence bool and
hash), then world/process and unit-rule draft hashes. The publication identity
is SHA-256 of the canonical complete replacement OC2GFX01 image.

The actual trusted host validates the current unit-rule parent/session/revision
and explicit confirmation before using the captured source. It imports all63
unit sprites, retains all64 markers and optional editor backdrops, preserves
other families and preflights the aggregate archive limit before publication.
It writes no sheet file. The parent draft remains open; parent Cancel cannot
undo an accepted import. Rejected imports do not publish resources or revisions.

Replay supplies the recorded source through the same host operation, decodes
the recorded image, and audits receipt, count, source read, output identity,
world/process and draft state. A successful operation may deliver its complete
owned replacement archive to an isolated in-memory consumer; that callback
must not write external files. Codec and recorder budgets charge twice the
serialized input size plus the normal frame allowance. Budget exhaustion makes
capture unavailable without undoing accepted resource changes. Tapes without
this input keep their prior version selection.

The desktop ordinary/native owners bind this command to captured gameplay
resources. A first native source read uses bounded scenario BMP, scenario GIF,
then home GIF fallback; subsequent reads use accepted archives. Publications
update map-facing resources and native saves without writing a source sheet.
The desktop journals above admit only audited publications; untracked graphics
changes still reject capture. Interactive import controls remain separate.


## Version 30: trusted rule-linked bulk image imports

Version 30 adds owner-input tag31 while retaining the v29 unit-only input unchanged.
It stores parent:i32, revision:u64, session:u64, row:i32, action:i32, choice:i32,
path:text, confirmed:bool and optional image bytes (presence bool, i32 length,
at most4 MiB). Request enum values are retained even when invalid, so rejected
commands remain auditable. The resolved target follows: presence bool, kind:i32,
cell:i32. A present target must name a valid classic source cell. The result is
receipt followed by imported:i32.

Source capture uses presence bool, succeeded:bool and, on success only, i32 length
plus the complete OC2GFX01 archive. Success requires the target's sheet; failure
has no archive. Optional published SHA-256 (presence bool and hash), world/process
hash and the selected parent draft hash follow. Unknown parents use SHA-256 of
empty bytes; a missing recognized parent uses that parent's empty-row draft hash.
Source archives satisfy the existing byte/pixel bounds before publication. Codec
and recorder budgets charge twice the serialized input size plus frame overhead.

The command requires an active advance, unit, improvement or terrain rule-editor
parent and its current session/revision. It resolves staged fields, preserves
other kinds in the selected sheet, markers, backdrops and other sheet families,
and publishes the confirmed bulk import independently of parent Cancel. It
opens no paths and writes no sheet files. Cursor bulk imports are unavailable;
connected Hills/Mountains target selection retains its existing contract deferral.

Ordinary and native-scenario replay execute the same operation with captured
source bytes, audit the resolved target, source read, receipt, count, publication,
world and parent draft, and optionally deliver an owned complete replacement
archive to an isolated in-memory consumer. No source path or output file is used.
Desktop resource journals consume mixed v29/v30 imports in tape order. They
track which sheets have been accepted. A read for an existing sheet must match
the last accepted complete archive. A first read for a missing sheet may add
only that sheet: removing it must recover the last accepted archive exactly.
Rejected reads/imports do not advance this state; a rejection cannot declare a
publication. Each accepted input requires its next ordered announcement, including
identical replacements. Missing, extra, reordered or unannounced publications
reject capture/replay. Owned generic publication callbacks update the same live
resources as unit-only imports. Native saves and source-free ordinary/native
replay retain all accepted families; the existing unit-only wire path remains v29.


### Captured council video inputs

OC2ENV04 contains the OC2ENV03 fields, allowing an empty graphics archive, then
an i32 length and captured OC2CVD01 component. The movie component must contain
all three era entries, including observed absences; an uncaptured empty set uses
the previous canonical environment versions. It retains the initial checkpoint's
movies independently of later sound/graphics publications. Paths are inert
identities during replay. Source-free playback never probes them.

The current environment bound is 64 MiB plus
`ClassicCouncilVideos.MaximumBytes + 4`; the component independently limits all
encoded movie bytes to 128 MiB. Ordinary media uses OC2GRC03 to retain the same
set. Its enclosing capsule/input budgets include the same movie allowance.
Other individual text, wave, storage, graphics and gameplay-tape limits are
unchanged. Earlier 64/144 MiB receipts above retain their historical scope.

## Version 33: native hotseat owner inputs

The shared owner-input codec now admits `native-hotseat-owner/1`. This profile
uses version 33, the existing scenario-audited boundary and effective rules hash,
and the existing scenario/player command and binding records. Other profiles
cannot encode its new inputs, and decoding rejects a version/profile mismatch.
Versions 1–32 retain their existing encoding.

The additional input tags are:

| Tag | Input | Fields |
| --- | --- | --- |
| 33 | Owner advance | changed:bool |
| 34 | Private access | accepted:bool, passwordSupplied:bool, granted:bool |
| 35 | Normal handoff reply | accepted:bool, passwordSupplied:bool |
| 36 | Explicit command retirement | command:u64, retired:bool |
| 37 | Player update delivery | controller:u64 |

The hotseat owner records one advance around its complete handoff/round dispatch;
runtime inputs nested inside it are not separately replayed. Draining player
updates is explicit because queued delivery can prevent command retirement.
Dialog timeouts retain the existing timeout input and require a live deadline.
Private-access and handoff inputs contain no password text. A trusted host supplies
credentials again; the real N04 password check and recorded outcome must agree.

The boundary's scenario digest additionally binds the complete native world/process,
active leases and their delivery buffers, retained normal seat, temporary access,
pending private/handoff prompts, host round and retired-command list. Both RNG
positions and exact command/interaction audits remain separate fields. Optional
pre-input host views use the existing cursor/selected-city encoding. This audit is
not a new gameplay checkpoint or a claim of original-engine RNG compatibility.

`OC2HRP01` contains the eight-byte magic, i32 owner length, exact OC2HOT owner
bytes, i32 replay length, version-33/34 replay bytes, then SHA-256 of all preceding
bytes. Components retain their existing bounds; the envelope is bounded by
`NativeHotseatOwnerStateCodec.MaximumBytes + SinglePlayerReplayCodec.MaximumBytes
+ 48`. Decoding is inert and rejects unsupported owner/input profiles. This is a
private archive: its initial owner contains saved world and authentication data,
even though subsequent input frames never retain entered passwords.

Replay requires an independently restored/authenticated native scenario owner,
exact engine/services identities, approved initial scenario leases and explicit
approval of newly recorded task bindings. It uses isolated external services and
does not execute producer Lua or open recorded paths. Divergence invalidates the
candidate, which must be discarded. Initial player automation leases require the
exact saved identities to be independently approved and claimed after private
authentication. Their saved command history and delivery buffers form part of the
initial audit; replay uses those clients rather than binding replacement controllers.
Missing or different initial identities reject before input execution. This uses
the existing native owner and input encodings, without serializing a task interpreter.
Classic file saves, password changes, explicit stop and expired-council closure are not admitted
by this initial journal profile. Unsupported live work invalidates recording while
ordinary play continues. The desktop capsule below supplies captured services and
explicit replay consent; its timed extension supplies recorded human-turn timer inputs.


## Desktop native hotseat replay (`OC2DHR01`)

The automation launcher's human recording mode can start from an OC2DHT03 native
scenario save. Loading retains its existing script approval and private password
checks. Recording begins at authenticated supported input, before producer tasks
run, and captures before task/owner teardown. Canceled candidates do not contribute
a segment. Recording failure leaves play intact and rejects export.

The envelope is eight ASCII bytes `OC2DHR01`, i32 OC2HRP01 length and bytes, i32
services length and bytes, 32-byte final world/process SHA-256, then SHA-256 of all
preceding bytes. Its total limit is `DesktopReplaySegment.MaximumBytes`.
Services contain an i32-length OC2GRC01 resource archive, u8 scenario-text preparation
flag, UTF-8 storage-root text (i32 byte length), i32 file count, then ordinal-sorted
UTF-8 leaf names and i32-length file bytes. They end with i32 cursor X/Y, u8 selected
city presence, and optional u16 city slot/u32 lifetime token. Existing resource and
storage bounds apply. Decode rejects malformed, duplicate or noncanonical inputs.
Recorded paths identify captured inputs; replay uses memory storage and captured
text/media, without opening the original files or executing producer tasks.

The engine identity uses `desktop-hotseat-owner/1`; the native journal's services
hash covers the exact service bytes. Both identities are checked before restoring
or requesting credentials. Replay separately approves the initial scenario grants
and all newly recorded bindings, authenticates the initial owner and supplies each
recorded password-bearing answer again. No entered password is inferred from the
private owner archive. Frame audits compare commands, complete world/process and
owner state, and both random streams; final world bytes receive an additional hash
check. This private archive includes saved authentication data and is not encrypted.

`--replay TRACE --output WORLD --hotseat-credentials FILE --approve-scenario-commands`
uses a bounded JSON array of password strings in prompt order, including the initial
password and any deliberately failed attempts. Missing or surplus entries reject;
no output is written until replay and credential consumption both succeed. The
approval flag explicitly approves the trace's scenario command authority. API hosts
can inspect exact grants/bindings with `DesktopHotseatReplayConsent.Approve` instead.
Mixed `OC2MULT1` sequences retain the same consent requirement for each hotseat owner.

Owners containing initial player automation leases additionally require
`DesktopHotseatReplayConsent.ApprovePlayers` to approve their exact identities.
The launcher supplies that approval only with `--approve-player-commands`, after
`--approve-scenario-commands`. Missing/declined player approval rejects before
restoration or password requests for that owner, and produces no output file.

This profile admits untimed native scenario owners with scenario scripts enabled,
including explicitly approved initial player automation leases. Enabled timers use
the extension below. New/classic hotseat setup recording,
password changes, classic saves, explicit stop and expired-council closure retain
the underlying journal exclusions. See [desktop M5 acceptance](m5-acceptance.md) for scope.


## Version 34: hotseat timer inputs

Version 34 retains the version-33 `native-hotseat-owner/1` manifest and full
owner/world/process/authority/command/RNG audits. It adds two input tags:

| Tag | Input | Fields |
| --- | --- | --- |
| 38 | Timer callback delivery | registration:u64, nonzero |
| 39 | Outer timer control | resume:bool (false suspends) |

Registration IDs belong to the replay transcript, never native handles. The trusted
host delivers the identified callback within one owner frame; nested window replies
and publication belong to that frame. Suspend/resume likewise wraps its complete
operation. Replay requires a timer host and consumes its exact recorded services.
Version 33 cannot decode either tag; non-hotseat profiles cannot encode them.
Documents without these inputs continue to encode as version 33.

## Desktop timed hotseat replay (`OC2DHR02`)

Native-save owners whose initial turn limit is enabled use engine profile
`desktop-hotseat-owner/2`. The envelope is the OC2DHR01 layout with magic
`OC2DHR02` and an additional i32-length timer transcript immediately after services,
before the final world hash and envelope checksum. Both enabled and disabled
capsules can appear in the existing OC2MULT1 sequence. The services block appends
an i32-length initial timer image after its existing cursor/selected-city fields.
Initial timer and transcript must be present together, and the transcript must
have one frame for every owner input. The existing envelope total limit applies.

All integers below are little-endian; booleans are canonical u8 zero/one. A timer
boundary is s32 seconds, u32 full blink scalar, u32 last clock tick, then booleans
shown, registered, callback-pending and outer-view-suspended. Callback-pending
requires registered. This is isolated replay execution state: native saves still
use elapsed ticks and rebase the countdown after authentication.

The initial image is eight ASCII bytes `OC2TMI01`, a timer boundary, u64 last
allocated registration ID, i32 registration count, then registrations sorted by
ID. Each contains u64 ID, i32 delay in milliseconds, cancelled:bool and delivered:bool.
IDs are positive, strictly increasing and no greater than the last allocated ID;
that counter and the record count are at most 65,536. Delays are 0–500. Bootstrap
recreates the retained registration without reading a clock, scheduling a callback,
closing windows or mutating the game. A pending callback requires exactly one
uncancelled, undelivered registration; retained expired registrations remain valid.

The transcript is eight ASCII bytes `OC2TMR01`, i32 frame count (at most 65,536),
then each frame: i32 call count, ordered calls, and the resulting timer boundary.
There are at most 1,048,576 calls in total. Each call contains u8 kind, u64 ID,
u32 value and success:bool:

| Kind | Meaning | ID / value / success |
| --- | --- | --- |
| 0 | Clock sample | zero / exact tick bits / false |
| 1 | Schedule | next positive registration ID / delay 0–500 ms / whether registration succeeded |
| 2 | Cancel | existing registration ID / zero / false |

Each image is bounded to 32 MiB and rejects trailing bytes, noncanonical flags,
invalid counts or invalid call fields. The outer checksum covers the transcript;
the services identity also covers the initial timer. Replay consumes each call in
order, checks its registration/delay and exact after-input boundary, and rejects
missing, extra, unknown or duplicate deliveries. Cancellation does not retract an
already delivered callback. Replay never waits for wall time or starts a native
timer. Read-only save-time clock observations outside an owner input are omitted;
unrecorded mutations invalidate export. Recording failure leaves live play intact.

Scope remains authenticated native scenario-save owners with scenario scripts
available, including explicitly approved initial player automation leases. Initially disabled owners keep
the untimed profile and cannot subsequently enable an unrecorded timer. Password
changes, classic saves, explicit stop, expired-council closure and broader startup
profiles retain their exclusions. Consent, fresh authentication, private archive
handling and complete world/RNG auditing are unchanged.


### Captured wonder video inputs

OC2ENV05 extends OC2ENV04 with an i32 byte length and captured OC2WVD01 component.
It permits legacy uncaptured council input but requires all 28 wonder entries.
Each wonder retains its selected encoded video, optional soundtrack and path
identity, including explicit absence. Replay never reopens movie paths or
reselects current stock content. The native environment and ordinary-media
budgets add `ClassicWonderVideos.MaximumBytes + 4` to their council-era limits;
OC2GRC04 carries the same component for ordinary replay and desktop saves.
Desktop playback position is cosmetic and is not a gameplay replay input.

### Captured herald video inputs

OC2ENV06 extends OC2ENV05 with an i32 byte length and captured OC2HVD01 component.
OC2GRC05 appends the same component after the wonder component for desktop saves
and ordinary replay. Earlier council/wonder components may be uncaptured; the
herald component must contain all 21 selections. Older envelope versions retain
their canonical encoding and never acquire herald content during restoration.

OC2HVD01 starts with its eight-byte signature and i32 count (zero for standalone
legacy uncaptured input, or 21 in tribe order). Each entry contains an i32 UTF-16
code-unit count and path, two blobs for encoded video and optional soundtrack,
then five inclusive i32 first/last frame pairs in greeting, idle, pleased, refusal,
angry order. Each blob has an i32 length: -1 is absent, zero is present-empty.
A soundtrack requires a video. Paths are bounded to 32,768 code units; ranges
require nonnegative first and last >= first. A 32-byte SHA-256 covers all preceding
bytes. Combined encoded payloads are bounded to 128 MiB; the component maximum
is `128 MiB + 21 * (32768 * 2 + 52) + 44` bytes.

Scenario/home AVI capture uses P10's original ranges. Stock fallback substitutes
both bytes and the pinned replacement's authored ranges only for absent input.
Replay and restore use these captured selections without opening stored paths or
consulting a newer catalog. Environment and ordinary-media limits add
`ClassicHeraldVideos.MaximumBytes + 4` to their wonder-era bounds. Transient
playback position, Skip and Replay remain cosmetic, not engine replay inputs.


### Captured ending video inputs

OC2ENV07 extends OC2ENV06 with an i32 length and captured OC2EVD01 component,
as defined in the [classic resource contract](content/classic-gameplay-resource-format.md#captured-ending-movies).
OC2GRC06 carries that same component for ordinary replay and desktop saves.
Earlier components may be uncaptured. Old environment versions keep their
canonical encoding and never reopen a source to obtain movie bytes. Environment,
ordinary-media and enclosing replay limits each add
`ClassicEndingVideos.MaximumBytes + 4` to their herald-era bounds.

The current private V08 notice carries a semantic ending identity. Desktop
playback derives from that identity and the archived content. Skip, Replay,
frames and decoder failures do not submit commands or consume random state.
Accepting the existing Continue action owns the actual V08 continuation. Native
packages retain optional ending video resources in their existing content archive;
those resources never fall back to classic or stock movies. Native owner codecs
explicitly reject pending ending interactions rather than dropping this identity.


### Captured launch video inputs

OC2ENV08 appends an i32 length and OC2LVD01 after OC2ENV07's ending component.
OC2GRC07 retains the same component in ordinary replay and desktop saves.
Environment, ordinary-media and enclosing replay bounds add
`ClassicLaunchVideos.MaximumBytes + 4`. Earlier environment versions remain
canonical and cannot authorize a fresh media read. Native packages retain their
optional `spaceship.launch-video` in the existing content archive.

The accepted launch now has its own private Continue stage, recorded as an
ordinary interaction/reply by live replay. Media playback never submits a reply,
rerolls a result or mutates the ship. V07 launch follows the accepted continuation
once; pending-launch owner snapshots remain rejected. Existing recorded inputs
that omitted this newly integrated stage cannot silently stand in for its reply.


### Classic map export (version 35)

OC2REPLY version 35 extends the single-player editor profile with a `MapExport`
boolean on every Save input, following `RuleContinuation` and `ScenarioExport`.
At most one of the three flags may be set. Version 35 retains the prior editor
fields and scenario-audit presence flag; versions 33/34 remain the hotseat-only
profiles. A map export cannot occur in a hotseat tape. Earlier tapes keep their
existing encoding.

The trusted owner captures F06's raw map stream (header, separate X/Y start arrays,
and tiles) without game-save preparation. The selected path is used exactly as
recorded. The existing Save status and attempted-byte SHA-256 cover successful
output and open/write/close failure. Playback uses bounded memory output, never
the recorded external path, and verifies the same state audit and output hash.
The export has no world, process, publication-revision or random-stream effect.

### Pixel acceptance and capture keys (versions 36–38)

Version36 adds input tag40 for pixel acceptance: selected parent/request, source
archive identity, owned draft dimensions/key/pixels/palette, marker and confirmation;
then target, result, optional captured source archive, publication hash, observed
file output, world hash and parent draft hash. Pixel file output permits three
source reads. Version37 additionally permits four fallback reads for ordinary
asset exports (tag32); it does not change pixel inputs. These are single-player
editor formats; hotseat remains on its separate profiles.

Version38 adds input tag41 with the same payload as tag40. Tag41 decodes
with `SampledKey=true`; tag40 retains `SampledKey=false`. Version38 live edits
use tag41 (version39 routing uses tag44 below). They normalize logical9→7 and capture the accepted
sprite with the normalized top-left pixel as its transparency key, as specified
by S04 §10 and P03. The incoming key still describes the draft, not its acceptance.

Version36/37 pixel frames decode with `SampledKey=false`. Replay alone preserves
their earlier incoming-key behavior, including exact publication and file-output
hashes. Existing OC2GFX01 resources retain their stored keys without migration.
Version38 carries the flag per frame so an old history can be followed by new
edits. Histories containing only legacy frames retain their older encoding;
the unchanged payload size preserves prior capture-budget accounting. Changing the flag
without matching recorded effects is detected by the existing replay audits.

The flag grants no command or file authority. It is absent from live pixel edit
requests, and playback still uses isolated captured source/output services.

### Connected terrain admission (version 39)

Version39 enables the resolved Hills/Mountains target mapping for new asset
inputs. Tags42/43 are rule asset import/export; tag44 is sampled-key pixel
acceptance and tag45 retains incoming-key pixel acceptance. Their payloads are
unchanged from tags31/32/41/40 respectively; the tags encode
`ConnectedTerrain=true`, without adding payload bytes or capture-budget cost.
New live asset commands always use the current routing and sampled pixel keys.

Earlier tags decode with `ConnectedTerrain=false`. During replay only, the
trusted source query rejects Hills/Mountains Icon requests with a nonzero choice,
as the old implementation did. Other targets and all authority, revision,
source/output and effect checks still run normally. This preserves recorded
rejections that the old desktop UI could not offer but the trusted host could
receive. Admission is selected by the input tag, never inferred from a claimed
result. Mixed histories retain both versions per input; legacy-only histories
retain their previous wire format. Version39 is single-player editor scope and
retains the version35 Save flags and version37 output-read bounds.

The new admission flag is absent from live edit requests and grants no scenario,
player or file access. Physical sheet cells and stored OC2GFX01 keys are unchanged;
archives need no migration. Initial and accepted relief presentation uses the
corrected P03/S04 bank mapping, independent of replay's historical admission mode.

### Menu stack deletion (version 40)

Version 40 adds owner-input tag 46 for the P05 menu request to destroy
the cursor stack and then run U04 `focusActive(0)`. It uses the exact
tag 20 payload, including both optional fields so rejected drafts round
trip. Only cursor requests can be accepted with refocus. Tag 20 still
means deletion without refocus, including Ctrl+Shift+D and the supplementary
editor. Tapes without the new input keep their previous encoding.

The trusted destruction port owns both steps. A successful menu deletion
appends one focus operation to the same command, even on an empty square.
Its native descriptor is `editor.destruction` version 2. Version 1 retains
the previous behavior. Neither descriptor is offered to player or scenario
clients. The descriptor distinguishes the two requests across a queued
native save. Existing capture limits apply while a child decision is live.


### Open city during replay (version 41)

An open city window changes automatic turn advancement when the game
prepares a city report. A map selection alone does not. When any frame
has an open city, the writer prefixes the existing version field with
u32 41. The following base version still selects all input, owner and
boundary rules, including hotseat versions 33 and 34. The total envelope
limit stays unchanged.

The frame view's presence byte becomes a tag. Zero means absent, one
means present with the window closed and two means present with the
window open. Both present forms retain the cursor and optional city
target. Advance chain links use the same tag. Reject unknown tags,
nested extensions and version 41 tapes without any open window. Older
formats still reject tag two and restore the window closed. Save files
are unchanged.

OC2ENV09 appends the [OC2GRC08 artwork fields](content/classic-gameplay-resource-format.md#oc2grc08-desktop-artwork)
(beginning at the sheet count) after OC2ENV08 launch media. The same bounds
and validation apply, with the existing total environment limit. An uncaptured
launch archive is allowed in this version. Only captured artwork triggers this
version. The engine tape, replay limitations and earlier versions are unchanged.
