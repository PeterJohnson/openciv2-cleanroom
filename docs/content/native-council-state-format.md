# Council continuation: OC2CNL01

This bounded, inert component retains a yielded P09 council interaction. It owns
neither world nor rules nor RNG. The enclosing owner restores those and the
selected content archive. No callback, executable code or authority is serialized.

The envelope is eight ASCII bytes `OC2CNL01`, the fields below, then SHA-256 of
all preceding bytes. Its maximum size is 2 MiB. Integers are little endian;
flags are bytes restricted to zero or one. Nullable strings use the shared
owner encoding: signed i32 UTF-16 code-unit count (-1 for null), then u16 units,
with at most 65,536 units. Nullable i32 and InteractionSpec use the existing
OC2OWN value encodings.

| Field | Encoding |
| --- | --- |
| Actor | i32 civilization |
| Recipient | existing ParticipantId encoding |
| Prepared advice present | flag |
| Prepared advice, when present | seven i32: civilization, era, Military, Science, Economic, Foreign, Domestic |
| Source identity | nullable source-document SHA-256 string |
| Selected locale | nullable string |
| Anarchy | flag |
| Active advisor | nullable i32 |
| Cached category count | u8, at most five |
| Each category | u8 advisor; u8 response count, at most two; required response-ID strings |
| Visible prompt | existing required InteractionSpec |

Era and advisor values follow the Core enums. Categories appear in ascending
advisor order without duplicates. Advice contains valid P09 opinion numbers for
all five advisors. A normal authored council must include the initial Military
selection and its active category. Anarchy retains prepared advice but has no
active advisor or cached normal categories. Stock summaries have no advice,
source identity, locale, anarchy or selections and retain their original prompt.

An authored restore requires the same source-document SHA-256 and locale.
For classic text, these identify the deterministic compiled dialogue document
and captured filename extension. Recompilation uses only archived text; classic
era/frame operands remain distinct from native video resources.

Restoration rebinds the opening and selected response nodes to the archived catalog, retaining
caption text, resource bytes and frame ranges there rather than duplicating media
in the continuation. It validates that a possible path emits exactly the saved
response sequence under the prepared opinions, repeated-speaker rules and
three-chapter cap. Constant probability gates permit only their possible outcome.
This reachability check visits at most three states per graph node and samples
nothing. The regenerated visible prompt must equal the saved prompt. Restore
runs no opinion preparation and consumes no presentation choices. Unvisited
categories select normally when first requested after restore.

## Command owners: OC2ONE12, OC2OWN16 and OC2HOT11

The ordinary owner appends shared rate holds and a required pending council
command after its existing metadata. The scenario owner appends the player
extension, rate holds and that command. Hotseat uses the version 7 envelope flags
with a zero pending-host-event flag and writes the command after rate holds.
Existing control and edited-event prefixes can enclose the new mechanic versions.
Every previous version retains its byte layout.

The command record consists of the existing CommandActor, CommandRequest,
CommandDescriptor, CommandUpdate and nullable OperationInput, then a flag for a
retained council. When present, an i32 byte count and complete OC2CNL01 component
follow. A queued command has no retained operation, effects or interaction and
carries Begin or Cancel. A retained command has either its matching visible
interaction with no ready input, or Pending status with an accepted choice or
cancellation. It retains command/interaction IDs, effects and delivery cursors.

The exact `council.open` descriptor, empty arguments and result, recipient,
actor, frontend/approved automation binding and accepted reply authority are
validated. Other live player, round or scenario continuations cannot compete.
Hotseat requires the normal seat and conceals both prompt and queued work until
that seat authenticates. Task, timer, external media and desktop presentation
archives remain the enclosing save transaction's responsibility.

This profile covers the explicit player command. Councils opened inside F04 use
the [OC2TNT01 enclosing notice/round checkpoint](native-turn-notice-state-format.md).
OC2CNL01 alone does not retain their surrounding turn. Video playback remains a
separate integration.
