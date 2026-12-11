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

## Desktop authoring and startup

The desktop **New / load game → Edit scenario package** view edits a source
manifest draft, with explicitly selected base manifests and language. It can
also read and revise the selected manifest in an existing `.oc2pack` archive.
**Format draft** is an explicit JSON formatting action; it preserves integer
lexemes and rejects duplicate keys. Every edit invalidates the prior candidate.
**Validate draft** runs the existing resolver, captures the exact selected inputs
and shows the behavior fingerprint, scenario rule source and declared task hashes,
read scopes, operations and recipients. Validation does not authorize or execute
tasks. An empty override retains an archive's selected language or a source
manifest's default. A missing requested language uses the ordinary resolver's
default; the summary displays the language actually selected.

**Export captured package** writes the validated bytes using the existing
`OC2PACK1` envelope and `.oc2pack` extension. Later source-file changes do not
change that candidate. Output is staged in the destination directory, flushed,
and replaced after the final cancellation check. Failed publication removes its
staging file. An archive draft can select only resources already captured under
that owner; use an explicit source manifest to add new resources. Base packages
are immutable pinned inputs to the draft, not searched-for adjacent folders.

**Start package** accepts either a manifest or `.oc2pack`. An archive can switch
among its complete captured locales without reopening source identities. Starting
its declared tasks still requires the launcher's explicit script-enabling choice;
when scripting is unavailable, only a clearly labeled recovery start is offered.

This editor authors a content package, not a live-world save or a replacement for
classic `.SCN` export. It does not edit child resource documents inline or replace
a running owner's rules. Package validation cannot promise successful execution
of arbitrary scripts or complete runtime text coverage. Existing session admission,
script capability checks and continuation formats remain separate boundaries.

## Exporting a current desktop world

**Edit world → Scenario parameters → Export current-world package** authors a
new starting-world overlay for a standalone native single-player package. It
uses the current world and the exact captured base chain; it never reopens source
paths. All scenario rows remain declared, with the selected row's world replaced.
Inherited briefings, locale catalogs, gameplay definitions, task descriptors and
resource provenance remain associated with their captured owners. Task bytes and
requested grants are data; starting the exported package still requires the
ordinary launcher consent.

The admitted profile requires enabled editing at idle human input, package-owned
rules, unchanged live definitions/retained rule metadata and unedited native event
definitions. Enabled scenario tasks, used scenario authority, scenario variables,
edited desktop graphics/sounds, installation-backed games and restored desktop
owners are currently rejected. Hotseat and network owners have no export port.
Classic scenario export and exact native saves retain their existing roles.

This is a **new scenario**, not a continuation: S01 setup and ScenarioLoaded run
again, events begin from their authored definitions, task state/grants do not
transfer and startup chooses fresh F01 random seeds. The F06 scenario writer
retains its ordinary preparation effects in the live owner; later packaging or
publication failure does not undo those accepted effects. It records the existing
scenario-save replay input, without a new replay version or checkpoint branch.

The asynchronous chooser freezes game pumping and checks the original editor
revision before preparation. Cancellation and stale selections write nothing.
The selected briefing is validated before preparing the world. Publication uses
the same private staged file and atomic replacement as offline package authoring.
The bundled English package supplies independently authored fallback briefing
text, including raw technology paradigm `/10` and formatted start/end dates.
