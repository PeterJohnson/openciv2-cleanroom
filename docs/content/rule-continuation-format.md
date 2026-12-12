# Ordinary rule continuation capsules

`RuleContinuationCodec` versions 1–3 store an ordinary classic-world save together
with its explicit gameplay selection. Ordinary single-player and hotseat owners
load these capsules through `LoadContinuation`; custom owners write them through
F04 autosave rotation. Single-player also exposes `SaveContinuation`; desktop
hotseat manual saves use the exact [native owner format](desktop-hotseat-save-format.md).
The extension is `.oc2save`. `SaveClassic` remains an explicit
classic-only export/recovery operation. No reserved classic bytes are repurposed.

This is a rule-bound F06 continuation, not a full-engine or Lua VM checkpoint.
Loading uses the host's explicit fresh F01 RNG seeds, as ordinary classic loading
does. Pending commands cannot be saved; loaded candidates finish existing F06
completion before becoming ready. Native scenario owners use a separate
[scenario capsule](scenario-continuation-format.md) and
[owner state](native-owner-state-format.md) for supported pending work.
Desktop selection/capture UI and executable hooks are not implied by this codec.

## Binary envelope

Envelope integers are little-endian signed i32. A block is a positive byte count followed
by those bytes. Text is a block of strict UTF-8, at most 4,096 bytes. No path is
opened by the codec; resource names are contained resolver keys, and backing
identities are retained source receipts.

Fields, in order:

1. Eight ASCII bytes `OC2RULE1`, `OC2RULE2` or `OC2RULE3`.
2. Initial rule-selection identity JSON block, at most 64 KiB.
3. Exact gameplay manifest block.
4. Resource count, 1–64.
5. Each resource: path text, backing-identity text, exact byte block. Records
   have unique ascending ordinal path order.
6. Versions 2–3: live rule identity JSON block (64 KiB maximum), then a
   canonical native definition carrier block (64 MiB maximum).
7. Version 3 only: installed tribe parameter block, exactly 105 bytes (below).
8. Classic save byte block, at most 32 MiB.
9. SHA-256 of all preceding bytes, 32 raw bytes.

The complete capsule is at most 112 MiB + 512 KiB. Manifest plus selected source
bytes are at most 16 MiB in both `GameplayContent` admission and `GameplayArchive`.
Lengths and remaining input are checked before allocation; duplicate/unsorted
resources, trailing bytes, malformed UTF-8 and damaged digests reject. The digest
detects damage and binds content, not author authenticity or execution authority.

Identity JSON is the `GameRuleIdentity` object with exactly these fields:
`Format`, `Target`, `BundleId`, `Revision`, `CustomMode`, `GameplaySha256`,
`BehaviorSha256`, `BindingSha256`, `RulesSha256`. `Format` is
`openciv2-game-rules/1`, `Target` is `classic-mge-5.4.0f`, `BundleId` is a semantic
ID, and `Revision` is a canonical positive decimal **string**. `CustomMode` is a
Boolean and each hash is 64 lowercase hex characters. The writer uses canonical
JSON; object order has no semantic effect. Unknown/duplicate fields, malformed
values and unsupported identities reject. See [replay](../replay-format.md) for
the canonical identity fingerprint's separate use.

Identity version 2 adds required `HookBindingsSha256` and `HookProviderSha256`
for numeric hooks. Version 3 requires `CalculationBindingsSha256` and
`CalculationProviderSha256` for [whole calculations](../rule-calculations.md),
and includes the numeric-hook pair only when those hooks are also selected.
Executable identities require custom mode. Source archives and installed-binding
checks cover both kinds; the capsule's binary envelope is unchanged.

## Selection and installation

The archive reopens only its declared resolver entries in memory. The ordinary
gameplay parser validates the manifest and each exact source hash; missing,
additional, aliased or unresolved sources reject. Version 1 explicitly maps to
the bundled classic behavior definition, whose semantic identity remains pinned
separately. No adjacent behavior or script file is discovered. Resource receipts
and provenance survive re-encoding independently of semantic identity.

The capsule's bundle ID/revision/mode and gameplay/behavior fingerprints must match
the reloaded archive. The host still supplies classic content/text services. In version 1 it supplies
the selected classic rules as well.
Session then binds and installs those rules into a fresh candidate, compares the
complete effective identity (including resolved bindings and normalized installed
tables), and only then constructs gameplay/presentation. A changed installed rule
rejects without replacing the active owner or beginning scenario/load effects.
Classic scenarios and saved event catalogs are admitted, including event blocks
without scenario flags. S01 startup binds the explicitly selected rule bundle
before scenario effects; F06 resume retains saved event state and its consumed
one-shot actions. Declared scenario variables and native package event sources
still require the native scenario profile. Task/grant authority is not encoded
by a rule capsule.

F06 still owns preparation effects and coherent classic encoding. The wrapper
encodes the complete capsule before opening the external output; open, write and
close failures retain their truthful status. Storage owns atomic replacement.
Custom autosaves map the local current/backup `.SAV` or `.HOT` names to `.oc2save`, while
retaining F04's rotation and output-directory behavior. Classic-mode autosaves remain classic files while the installed identity matches
the initial selection and no unit/tribe metadata differs. After rule edits they also use capsules and `.oc2save`
rotation. Explicit classic exports do not claim custom continuation.

Replay version 5 distinguishes capsule saves from classic exports and hashes the
actual attempted outer bytes. The producer source archive is therefore part of
initialization capture; an equivalent semantic bundle with different source bytes
is insufficient for exact-output replay. Loaded continuations replay from the
same capsule and explicit load seeds, without implicitly restoring an old VM or
substituting default rules.

Hotseat loading retains the roster, saved civilization, private authentication and
F06 completion before N04 play. Rule identity admission previews N01’s specified
double-movement transform on an owned definition snapshot; the real table and
applied flag remain untouched until startup. This permits both ordinary movement
settings without accepting changed base rules or replaying a transform. The rule
capsule does not contain future classic text/media or the engine RNG checkpoint:
hotseat autosave loading still requires selected classic content and explicit fresh
seeds. The separate full native manual-save route requires neither. Custom hotseat
scenarios and scenario event catalogs require their own package profile.

## Live definitions in version 2

When live tables differ from the initial rule selection or unit metadata is present,
the capsule carries both
identities and the exact live definitions. The original identity remains the
owner/replay admission identity after loading, so subsequent saves and autosaves
continue to retain the edits. Native owner restoration preserves the same pair.
Owners without table changes or unit/tribe metadata retain the version 1 envelope and
its installed-rule check.

The definition carrier is `NativeProcessCodec.EncodeDefinitions`: a canonical
native process with only definitions populated, no executable providers and no
live process preferences, labels, counters or leader customizations. Decode
re-encodes the carrier to reject unrelated state. Definition and behavior hashes
must match the live identity; both identities must match the selected source
bundle. Admitted hook/calculation providers are rebound against saved definitions
and the complete live identity is checked before gameplay construction. No code
runs merely because the capsule contains a provider identity.

Version 2 bypasses F03 table normalization. In particular, S04's retained Enabled
flags, relinked prerequisites and names survive even when a fresh RULES import
would derive different Enabled flags. F06 still restores world records and its
per-civilization leader text normally. A hotseat snapshot already contains the
saved double-movement transform; its applied flag is restored before startup so
N01 does not apply it twice. The archive retains source provenance, while the
live table records accepted edits even if RULES/BAK output failed or wrote only a
home backup. This does not make classic exports self-contained or remove the
host's remaining classic text/content dependency.


Unit compatibility metadata uses the definition carrier's explicit OC2PRC03/04
versions. No new outer capsule version is needed. Version2 is selected when either
live definitions changed or live unit metadata is present; in a metadata-only
change, initial/live semantic identities may be equal. The component and envelope
hashes still cover every metadata word. Decode exposes `UnitFlags` alongside
`Definitions`, and F06 loading installs the captured metadata instead of imported
input flags. A present all-zero block survives repeated saves and builtin autosaves,
which use `.oc2save`; an explicit classic export remains ordinary F06 output.

## Installed tribe parameters in version 3

S04 changes installed leader city styles and personality traits independently of
tribe definition defaults. Version 3 adds a block after the definition carrier:
21 rows in tribe order, each a little-endian signed16 city style followed by three
signed8 values (attack, expansion, civilization). The length must be exactly 105.
No count, padding, text, pointers, naming cursors or additional process state is
included. All signed values are retained without F03 clamping. The envelope
checksum covers the block, and malformed sizes/version downgrades reject.

Owners select version 3 whenever installed parameters differ from captured
definition defaults. Scalar-only edits therefore trigger `.oc2save` autosaves
even if the initial/live definition identities are equal. A complete definition
carrier and live identity accompany this block. When these parameters match
the defaults, owners use the older version selection; versions 1–2 remain readable.

F06 candidate loading restores the parameters after installing captured rule
text and before content-installed callbacks and world/load effects. The ordinary
F06 restoration of gender, names, custom markers and naming cursors is unchanged.
Repeated capsule/native-owner saves retain the parameters. Captured definitions
also restore each tribe's government 0 title directly: classic title triples
cannot represent that row because zero terminates their list. Renaming a generic
title does not silently replace a retained tribe title during native reload.

These additions do not make a plain classic export self-contained; its rule-file
requirements remain. Trusted tribe editor commands, replay inputs and desktop
controls are separate integration work.
