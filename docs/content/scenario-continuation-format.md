# Native scenario continuation capsules

`ScenarioContinuationCodec` joins a current F06 world, exact selected
content archive and logical native S02 event snapshot. Session exposes
`StartNativeScenario`, `LoadScenarioContinuation` and the existing
`SaveContinuation`; native owners also use `.oc2save` for F04 autosave rotation.
The distinct magic separates these capsules from ordinary `OC2RULE1`/`OC2RULE2`/`OC2RULE3` capsules.
No reserved classic bytes are repurposed.

## Current owner profile

This is an explicit native event/gameplay package over a declared classic scenario
world. The package supplies the starting world, gameplay bundle, event definitions
and media resources. Scenario `ruleSource: "package"` selects the complete native
rule catalog; omitted/`"host"` retains the original hybrid rule/label loader.
Native city names/preferences and registered text consumers come from the package;
the host supplies S01 presentation. Desktop entry and capsule reload can omit
the classic-content folder for package-rule scenarios, retaining explicit
absences for unselected classic resources. Host-rule scenarios still need that
folder. Complete base catalogs remain separate work. Desktop selection and localized briefings use
[the registered briefing profile](scenario-briefing-profile.md).

Fresh entry selects one declared scenario ID without a saved classic event block.
Single-player entry requires a single-player world; hotseat entry accepts
single-player or hotseat worlds and performs the full N04 roster selection. It runs F06 completion with native
events, then S01 briefing and player setup. Back retries the same package only when
the host accepts a retry; otherwise the candidate is cancelled. Failure or cancel
leaves the prior owner intact. There is no classic alternative-file selection or
adjacent EVENTS/script discovery for the explicitly declared world.

A continuation reloads its exact archived gameplay sources, installs rules from
the archived scenario's selected source and compares the complete effective rule identity before gameplay/load
effects. It restores saved native records and binds their actual objects to
archived media before F06 completion. Consumed flags, wildcard selections and
stored Unicode text survive. Native text is literal; classic `%STRING0` expansion
does not apply. Loading requires explicit fresh F01 seeds, like classic loading.

Manual saves require a ready owner with settled commands; autosaves run at F04's
completed-upkeep boundary. F06 preparation remains authoritative. Only the encoded
inner world omits classic events; the live event collection stays intact and its
separate snapshot retains every logical string slot. The wrapper admits and
encodes the complete capsule before opening external output. Open/write/close
failures retain their actual status. Current and backup autosave names map from
`.SAV` to `.oc2save`; F04 rotation and directory selection remain unchanged.
`SaveClassic` is a separate explicit export and can reject unrepresentable Unicode.

Pending decisions/tasks, VM state, grants and RNG continuation are not stored in
these F06 capsules. Saving during pending work rejects. Save inputs during an
admitted replay recording are audited separately; the capsule itself is not a
replay journal. Activating the host-issued [scenario client](../scenario-client.md)
rejects subsequent capsule saves, even after revocation, and skips capsule
autosaves before directory changes or backup rotation. This prevents a capsule
from omitting authority/task history while implying full continuation. The
separate [native owner](native-owner-state-format.md) and
[desktop checkpoint](desktop-scenario-checkpoint-format.md) profiles retain
supported pending work and authority. See [standalone desktop content](bundled-classic.md).

## Binary envelope

Envelope integers are little-endian signed i32. Each block is a positive byte count followed
by that many bytes. Fields in order:

1. Eight ASCII bytes `OC2SCN01` for single-player, `OC2SCN02` for hotseat,
   `OC2SCN03` for either local mode with captured live rule definitions,
   or `OC2SCN04` with definitions and installed tribe parameters. Version 5 uses
   `OC2SCN05` for either local mode with both scenario status flags clear, followed
   by one options byte: bit 0 includes live definitions; bit 1 includes tribes
   and requires bit 0. Only values 0, 1 and 3 are valid.
2. Initial rule-selection identity JSON, at most 64 KiB; same identity schema as
   [ordinary rule capsules](rule-continuation-format.md).
3. [Exact content archive](content-archive-format.md), at most 320 MiB.
4. Selected scenario ID as strict UTF-8, at most 4,096 bytes.
5. [Native event snapshot](native-event-snapshot-format.md), at most 64 MiB.
6. Versions 3–4, or version 5 with option bit 0: live rule identity JSON (64 KiB maximum), then a canonical
   native definition carrier (64 MiB maximum).
7. Version 4, or version 5 with option bit 1: installed tribe parameter block, exactly 105 bytes.
8. Current classic world image, at most 32 MiB, without a classic event block.
9. SHA-256 of all preceding bytes, as 32 raw bytes.

The complete envelope is at most 480 MiB + 128 KiB. Lengths, remaining input,
UTF-8, nested envelopes, integrity and trailing bytes are checked. The archive's
gameplay identity must match the capsule identity. The selected scenario must
exist, and the snapshot source owner/receipt must match the selected events
component. Versions 1–4 require a local scenario world; versions 1–2 also require the mode
named by their envelope. Version 5 requires a local world with both Scenario and
ScenarioExport clear. It retains the selected package identity independently of
those mutable gameplay flags.
Each owner rejects the other mode before loading; hotseat also checks the
projected N01 double-movement rule identity without applying it early. Session additionally checks
installed rule identity, event IDs/order and media bindings before effects.
Integrity detects damage and binds bytes; it does not grant execution authority.

The shared `S01.native-owner-*` and `F06.native-continuation-*` groups exercise
actual S01/F06 owner setup, retry/cancel, source-independent manual save/resume,
Unicode/literal text, consumed effects, custom rule identity, autosave rotation,
storage failures and rejection during pending decisions. These are implementation
integration tests, not independent original-game interoperability evidence.

Version 3 uses the same live-definition admission as
[ordinary rule capsule version 2](rule-continuation-format.md#live-definitions-in-version-2).
It restores accepted rule edits without F03 normalization, retains the original
identity for later saves, and verifies provider bindings before gameplay. Events
and media still come from the archived package and saved event snapshot. Desktop
selection and captured replay recognize the version 3 envelope. Old unchanged
capsules retain their prior layout and matching-rule requirement.


Version3 also carries present unit compatibility metadata through the definition
carrier's OC2PRC03/04 profile, including explicit zero overrides. Its `UnitFlags`
result is installed with the captured definitions before scenario gameplay. The
outer version and event/media provenance rules are unchanged; metadata-only
changes may retain equal initial/live semantic rule identities. See the ordinary
capsule's metadata description for byte ownership and validation.

Version 4 carries the same 21 signed city-style/personality rows as
[ordinary version 3](rule-continuation-format.md#installed-tribe-parameters-in-version-3).
It uses the same definition and identity admission, restores parameters before
F06 completion, and supports both single-player and hotseat scenario owners.
Scenario/event/media provenance and mode checks remain unchanged. Older
capsules retain their prior layouts when no installed tribe drift is present.

## Disabled scenario mode in version 5

S03 can disable Scenario without removing the selected native package, event
collection or accepted content. F06 ordinary saving then clears ScenarioExport.
The wrapper uses version 5 for that resulting single-player or hotseat world;
it does not re-enable scenario mode or change classic export bytes. Manual saves
and F04 autosave rotation retain the same content, events, edited rules and tribe
parameters. Loading retains the disabled mode and binds native events before
normal F06 completion. Older envelopes keep their previous admission rules.

Exact native owners also retain package identity independently of these flags.
Existing explicitly authorized scenario leases and queued replies survive native
owner restoration with the same authority checks. Changing the gameplay flags
does not grant new authority or remove the existing capsule restrictions on
script/task history. Initial native scenario selection still requires a declared
scenario world; this extension applies to continuation after accepted edits.
