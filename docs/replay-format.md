# Full-session replay file, version 1

`SinglePlayerReplayCodec` stores one generated/loaded owner's input journal and
an initialization manifest. This is a native project format, separate from the
classic file formats and the Alder Valley `LocalReplayCodec` formats. It contains
no Lua VM state or serialized world. The decoder has no file or execution access.
The digest detects damage; it does not authenticate the author or authorize play.

Desktop initialization capture, profile-specific reconstruction, isolated output
storage, replacement-session handling and launcher integration are still required.
The generic codec does not establish that a manifest is complete. A replay owner
must support the exact profile, verify its engine and selected input identities,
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
2. u32 version, exactly 1.
3. i32 manifest byte length, followed by the manifest bytes.
4. Tape bytes.
5. SHA-256 of all preceding bytes, including magic, version and manifest length.

The manifest is at most 4 MiB, the tape at most 64 MiB, and the envelope at most
68 MiB + 48 bytes. A tape has at most 65,536 frames. Files, parameters and command
arguments each have at most 256 entries. The reader bounds lengths before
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
list(frame), in that order. Each frame contains one input then its resulting
boundary. A boundary has this fixed 148-byte layout:

| Field | Encoding |
| --- | --- |
| Session | id |
| Observer civilization | u8 |
| Observation revision | u64 |
| Next command, interaction, controller | three ids |
| Gameplay RNG, presentation RNG, command audit | three hashes |
| Ready, needs input, stopped | three bools |
| Completed rounds | u64, at most `long.MaxValue` |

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
| 3 | Save | path text, save status, optional(attempted-output hash) |
| 4 | Stop | none |

A controller is required for submit/reply/text reply/cancel and absent for
advance/timeout/retire. Save status is u8: 0 Success, 1 Output. Attempted-output
hash records bytes sent to the actual save output even when completion failed.
No file contents are embedded in the manifest or save input.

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
