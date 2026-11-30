# Native event runtime snapshots

`NativeEventSnapshotCodec` preserves the complete logical S02 event records and
their native definition identities. It complements the
[exact source archive](content-archive-format.md): definitions and resource bytes
remain in the archive; current flags, operands, wildcard selections and stored
strings remain in this snapshot. Fresh definitions never replace that state.

This is one component of a scenario continuation. The session owner must capture
at a quiescent boundary, or separately persist the pending action and its accepted
effects. This snapshot does not store a suspended operation, world, RNG, execution
grant or task cursor. The [scenario capsule](scenario-continuation-format.md)
composes this state with a current world for quiescent owner save/resume; durable
pending work and native scenario replay remain required.

## Ownership and restore

`NativeScenarioEvents.Capture` requires the actual bound world's loaded event
collection. It copies values and string contents, preserving absent versus empty
strings and text after holes. The collection must still have the declared native
event identities in order; replacing its records outside the content owner fails.
Runtime flags and operands are captured as they stand, including Consumed and
wildcards that S02 has already bound. Strings are not refreshed from current names.

`Restore` requires an empty, unloaded candidate event collection. It parses the
selected archived definitions against installed rules, then checks the exact
source owner/receipt, count, event IDs/order and enabled sound/music bindings.
All entries are checked before publication. It installs the saved runtime values,
binds those actual record objects to the declared media, and marks events loaded.
Failed admission leaves the candidate untouched and the media selection unbound.
The enclosing session must also verify the installed rule identity and matching
world before running effects. No filesystem lookup or script execution occurs here.

`AcceptEditorChanges` explicitly accepts a completed S03 edit while gameplay is
stopped. The caller supplies every current logical event ID and its selected audio
resource ID, or null for classic filename fallback. It validates the full ordered
selection before publishing bindings. Surviving events retain their native IDs;
new events receive deterministic `editor.event.<logical-ID>` identities, with a
numeric suffix if that name is already used by the source or current bindings.
The original source archive/receipt stays unchanged. An unrelated append, reset
or replacement still invalidates capture until explicitly accepted. Cancelling
an editor restores original handles without accepting new bindings.

An edited graph keeps native logical music playback. An explicitly selected audio
resource must be declared with kind Audio and match the enabled wave's stored
path. Explicit null permits classic filename lookup for that event's wave only;
this is not an implicit fallback from a stale native resource. Missing resources,
stale selections and mismatched paths reject before binding publication.
An export failure after acceptance retains the new bindings and event effects. Media remains subject to the existing live sound option, native logical
track handling and rejection of stale/mismatched bindings.

## Binary envelope

Version 1 starts with eight ASCII bytes `OC2EVT01`. Integers and the scalar record
are little-endian. Text is a signed i32 UTF-8 byte count followed by strict UTF-8
bytes. Metadata text cannot be null. A runtime string count of -1 means absent;
zero means present empty. Embedded NUL and non-Windows-1252 text remain intact.
This is native persistence, not an original-game export.

Fields in order:

1. Magic.
2. Owner pack ID, canonical positive decimal revision and manifest SHA-256, as text.
3. Event source path, opaque backing identity and exact file SHA-256, as text.
4. Event count.
5. Each event's native ID, 444-byte scalar record and all 35 nullable string slots.
6. SHA-256 of all preceding bytes, as 32 raw bytes.

IDs, paths and hashes use the ordinary content definitions. Event order is
significant and IDs must be unique. The scalar record reuses F06's event codec
for the complete logical `EventValues` fields. It contains canonical logical
flags and values; classic string pointers, opaque bits and padding are absent.
The reader rejects scalar records that do not round-trip to this canonical form.
Classic string termination/truncation and Windows-1252 encoding do not apply.

Metadata fields are at most 4,096 bytes; each runtime string is at most 1 MiB.
The envelope permits at most 4,096 events and 64 MiB total. Counts, lengths,
available input, canonical scalars, duplicate IDs, UTF-8, integrity and trailing
bytes are checked. Integrity detects damage and binds bytes, not author authority.

The shared `S02.native-snapshot-*` groups cover owned copies, all string slots,
Unicode/empty/absent values, scalar fidelity, empty catalogs, rejected input and
atomic restore admission. An actual dispatcher integration consumes a load event,
binds a city-capture wildcard, persists both sources and state, then restores into
a new candidate. It checks skipped consumed effects, retained wildcard selection,
changed live operands and native media playback without classic filename lookup.
This does not establish pending-operation or full-world resume.

## Version 2: accepted editor graphs

`OC2EVT02` retains version 1's fields and limits, inserting one nullable metadata
text immediately after each event ID: the selected audio resource ID, or -1 for
explicit classic wave fallback. An empty string is not a valid resource ID.
Even an empty edited collection uses version 2. `EditedSounds == null` in memory
selects the unchanged version 1 contract; a present list must match the current
event count, including zero. Version 2 IDs need not match the original catalog's
count or order, but remain unique canonical content identities. The archived
owner and source receipt must still match, and declared resources are resolved
from that exact archive before restoration. Version 1 still requires the original
ordered catalog and retains its stricter media checks.

The same binding list joins exact-world owners through OC2OWN14 and OC2HOT09.
Their world block retains logical event IDs and aliases; rebind validates media
without replacing those records. `S03.native-edited-*` cases cover explicit
acceptance/cancellation, identity collisions, resource and fallback dispatch,
empty edited collections, inert codec rejection, sparse alias retention and cold
single-player/hotseat restoration. Owner-envelope fixtures author the documented
extension directly; trusted editor commands, replay and desktop controls are not
qualified by that evidence.
