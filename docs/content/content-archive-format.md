# Exact content source archives

`ContentArchive` and `ContentArchiveCodec` retain the selected pack inputs for
M5 scenario persistence. They use the existing [content resolver](data-format.md),
including inheritance, declared hashes, gameplay sources, media ownership and
the five localized catalogs. They do not define a second content selection policy.

This is a source archive, not a playable scenario continuation. It carries no
current world, consumed event state, pending operations, task cursors, script
grants or RNG state. Scenario owners must bind those separately before declaring
a complete resume. Loading this archive parses declared script descriptors and
retains source bytes; it does not compile or execute scripts or grant capabilities.
The [native event snapshot](native-event-snapshot-format.md) separately preserves
S02 runtime records and their media bindings. The
[scenario capsule](scenario-continuation-format.md) joins both with a current world
for the quiescent native owner profile.

## Capture and resolution

`Capture` wraps explicitly supplied mounts and records the resolver's actual
reads. It retains exactly the selected manifest chain, in base-to-selected order,
and the selected files for each owner. Unused mounted packs, overridden files
and undeclared adjacent scripts are absent. The selected effective locale is
retained, including the default chosen after a missing requested locale.
All resolved locale documents remain present, as in ordinary pack resolution.

File keys retain the directory and relative path supplied to the mounted reader.
Nested gameplay components therefore retain their scope independently of their
path. Exact bytes and opaque backing identities survive; keys are never permission
to open local paths. The manifest bytes retain provenance and parent identity.

`Load` mounts only these owned bytes and runs `ContentPacks.Resolve` again.
Missing/extra files, duplicate keys/manifests, unused packs, incorrect chain order,
changed descriptor hashes and an unavailable saved locale reject. Caller-supplied
`requireClassic` still applies the existing gameplay-value restriction. This is
resolver-level validation; each component's semantic decoder and the session's
installed-rule identity checks remain required before gameplay admission.

## Binary envelope

Version 1 begins with eight ASCII bytes `OC2PACK1`. Integers are signed
little-endian i32. A block is its byte count followed by the bytes. Text is a
strict UTF-8 block of at most 4,096 bytes. A source is identity text followed by
an exact byte block. Source identity and content requirements are checked by the
ordinary resolver; empty loose-resource data remains representable for its
owning decoder to validate.

Fields in order:

1. Magic.
2. Effective locale text.
3. Pack count, 1–64.
4. For each pack: manifest source, file count, then file records.
5. Each file record: directory text, relative path text, source.
6. SHA-256 of every preceding byte, as 32 raw bytes.

Pack order is the resolved inheritance chain. Within a pack, records have unique
ascending ordinal `(directory, path)` order. The writer canonicalizes record
order; the reader rejects noncanonical or duplicate records. Empty directory
means the mount root. Paths obey the ordinary contained-path rules. Backing
identities are opaque receipts, not filesystem access instructions.

The archive permits at most 4,096 files across all packs and 256 MiB of total
manifest/file source bytes, matching the resolver's default limits. Metadata is
also bounded: the entire envelope is at most 320 MiB. The reader validates counts,
remaining source budget and available input before allocation. Invalid UTF-8,
bad lengths, truncated fields, trailing bytes and a damaged digest reject. A valid
outer digest does not bypass manifest hashes or content admission. Digests bind
bytes and detect damage; they do not establish author authenticity or authority.

The `Pack.archive-*` shared groups cover inherited and localized content after
removing mounts, nested custom gameplay, native event/media/world resources,
declared Lua bytes without execution, exact encode/decode stability and rejected
malformed or inconsistent archives. These are independently authored format and
integration inputs, not original-game interchange evidence.
