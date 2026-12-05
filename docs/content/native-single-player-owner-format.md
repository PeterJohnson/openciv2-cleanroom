# Native ordinary single-player owner: OC2ONE01–OC2ONE16

Version 1 persists an ordinary generated, loaded or admitted classic-scenario
single-player owner at human input, a supported turn-entry event text/technology
choice, or an authored player dialog. It retains exact world/RNG, classic file
scratch, command histories and active ordinary automation leases. Native scenario
packages use OC2OWN instead. No scenario authority, interpreter stack, executable
delegate, external presentation or task state is stored here. This is an engine
component; the host must checkpoint every admitted task in the same transaction.

## Envelope

All integers are little endian. Eight ASCII bytes `OC2ONE01` precede five blocks,
each an i32 byte count and exactly that many bytes. A final SHA-256 covers all
preceding bytes. Unknown versions, trailing bytes, invalid lengths and checksum
failures reject.

| Block | Contents | Maximum bytes |
| --- | --- | --- |
| World | OC2WLD01/OC2WLD02 process/world | `NativeWorldCodec.MaximumBytes` |
| Gameplay RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Presentation RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Gameplay sources | OC2HOT01 gameplay source archive | 16 MiB + 64 × (16,384 + 12) + 8 |
| Metadata | Fields below | 64 MiB |

The total limit is the block limits plus 68 bytes (60 for versions 1–9). The gameplay source archive
uses the [hotseat format](native-hotseat-owner-format.md)'s manifest/resource
encoding; it does not contain hotseat owner data. Decode validates component
integrity, RNG state, source resolution and metadata without executing rules,
opening paths, creating a runtime or granting player authority. Full world schema
and live rule bindings are checked during candidate restoration. The default RNG
replay limit is one million draws and may be explicitly raised. Decoded values own
their storage; checksums establish integrity, not authentication.

## Metadata

Fields reuse the frozen [OC2OWN value encodings](native-owner-state-format.md),
including its version 3 pending-round and version 4 player extension:

1. `SinglePlayerOwnerState` base record (frontend/counters, terminal commands,
   queued deliveries/effect cursors, notices and prepared reports).
2. `ClassicFileSnapshot`.
3. Nullable `SinglePlayerInputState`.
4. Nullable `PendingRoundCommand`.
5. Player extension: exact frontend submission cursor (u64), automation list
   (i32 count, **0–128** entries), then nullable pending player dialog. Each entry
   uses the OC2OWN04 identity, cursor, deliveries, effect cursors and bounded
   production-notification encoding. The extension is always present, including
   when no automations exist, so retired frontend submissions remain represented.
6. Initial `GameRuleIdentity`, then live `GameRuleIdentity`.
7. `PreferenceSnapshot`.
8. Retained call-scope string.

Exactly one of human input or pending round is present. A player dialog requires
human input and its explicitly captured automation. Other pending mechanics are
unsupported. All OC2OWN04 ordinary owner, actor, command, private delivery,
deadline, production-queue and file-scratch checks apply, with no scenario grants
or commands. Submission cursors are checked even with an empty automation list.
Both rule identities match the archived gameplay bundle. Custom rules support
classic scenarios and event catalogs, including supported pending event choices.
Native scenario variable declarations still require the native scenario profile.

Restoration requires exact explicit approval of every archived player identity
before any lease is created. The saved world must be single-player with its local
human matching the frontend and no other human civilization. Candidate staging
restores world/RNG, live rules, files, input, pending replies and deliveries without
F06 loading, S01 setup, new-turn work or replaying consumed event effects. Authored
dialog deadlines rebase against the supplied clock. Restore runs no task; the host
must bind its saved tasks and presentation before installing the candidate.
Replay recording, native scenario authority and arbitrary pending mechanics are
excluded from this profile.


## Version 2 turn-event creation

OC2ONE02 uses the same five blocks and metadata order, and is required only when
the pending round dispatch is Creation (tag 5). Its dispatch and prepared prompt
use the same conditional OC2CON01 fields as OC2OWN05 in the
[native scenario owner contract](native-owner-state-format.md#version-5-turn-event-creation-extension).
The ordinary player extension remains always present and permits zero bindings;
there is no new extension-presence Boolean in OC2ONE02. Authority still belongs
to ordinary player controllers, with no scenario script grants. Version 1 rejects
creation and version 2 rejects other boundaries. Later text or settled input
returns to version 1. Older version-1 images retain their original layout.


## Version 3: retained trusted technology editor

OC2ONE03 retains the five-block envelope and all existing metadata fields.
After Call, append exactly one pending technology command using the
[OC2OWN06 extension](native-owner-state-format.md#version-6-retained-trusted-technology-editor).
It requires settled human input plus that command; a pending round or player
dialog cannot coexist. The existing player extension retains the exact frontend
cursor and any separately authorized automation bindings. PendingPlayerCommand
identifies the editor command so a restored desktop can follow its private
interaction or cooperative work. Older versions reject the extension and keep
their original layouts. Terminal editor commands continue to use OC2ONE01.


## Version 4: retained trusted research choice

OC2ONE04 retains the five-block envelope and existing metadata. After Call,
append exactly one pending research-choice command using the
[OC2OWN07 extension](native-owner-state-format.md#version-7-retained-trusted-research-choice).
It requires human input, with no pending round, technology edit or player dialog.
The existing player extension preserves the exact frontend submission cursor and
any explicitly authorized automation bindings. PendingPlayerCommand identifies
the edit, including queued, waiting and accepted-reply boundaries. Restoration
retains the recommendation, nested goal state, prepared prompt and reply without
executing them. Older layouts are unchanged; terminal commands use OC2ONE01.


## Version 5: retained trusted research completion

OC2ONE05 keeps the five-block envelope and existing metadata. After Call it
appends exactly one pending completion command using the
[OC2OWN08 extension](native-owner-state-format.md#version-8-retained-trusted-research-completion).
The always-present player extension retains the exact frontend cursor and
optional player bindings/deliveries. Human input is required and no pending
round, player dialog, technology edit or research-choice command may coexist.
Existing scenario authority is never synthesized for an ordinary owner.

Queued/cancelled-before-execution commands, waiting ordinary choice or nested
goal/grant/government prompts, and accepted replies/cancellations restore without
advancing gameplay. Prepared pages, committed effects, captured completed advance
and actual child states remain owned values. Earlier versions cannot reinterpret
this payload; their layouts are unchanged. Terminal completion records return to
the ordinary terminal history format.


## Version 6: government decisions and shared rate holds

OC2ONE06 retains the five-block envelope and the version-1 metadata through Call.
It then stores the shared government extension described under
[OC2OWN09](native-owner-state-format.md#version-9-government-decisions-and-shared-rate-holds).
Its explicit presence flags replace the older version-selected editor tail.
This version is emitted when a government selection is pending or shared rate
holds are nonzero. It therefore also supports an existing research/technology,
round or player-dialog continuation alongside retained holds, subject to the
normal exclusive-operation validation. The existing player extension always
retains exact frontend submission and delivery cursors.

Shared holds restore before any continuation binds; they also survive a settled
save after the rate action or government command completes or is cancelled.
Older envelopes retain their original layouts and initialize holds to zero.
PendingPlayerCommand includes the private government command. No authority is
created from its serialized descriptor. Restoration uses the actual government
selector and rate child without repeating normalization, city preview, setter,
announcement, tutorial or preference output.


## Version 7: ordinary player rate editing

OC2ONE07 keeps the five-block envelope and version-1 metadata through Call.
It appends three signed i32 shared holds (tax, science, luxury), then one required
pending rate-edit command using the
[OC2OWN10 encoding](native-owner-state-format.md#version-10-ordinary-player-rate-editing).
The always-present player extension retains exact frontend and automation cursors,
private delivery queues and effect cursors. The command belongs to the frontend
or one explicitly retained player automation; no new capability is created.

Human input is required, with no competing round, dialog or editor command.
Queued Begin/Cancel, waiting rate/hold submenus and an accepted Choice/Cancel are
supported. Shared holds restore before the actual scoped player action and its
input-completion tail. Prepared report/choices, draft, live baseline, committed
effects and accepted input are restored without executing them. The normal next
reply still rejects changed live government/tax/science. Once the rate child has
completed into a pending end-game outcome, that separate tail is not admitted by
this profile. Terminal rate commands use the earlier applicable format, including
OC2ONE06 when shared holds remain. Older layouts are unchanged.


## Version 8: trusted unit-creation editor

OC2ONE08 retains the five-block envelope and version-1 metadata through Call.
Append three signed i32 shared rate holds and one required pending unit-creation
command using the [OC2OWN11 encoding](native-owner-state-format.md#version-11-trusted-unit-creation-editor).
The existing player extension always retains exact frontend submission and
private delivery cursors, with optional explicitly approved automation bindings.

Human input is required with no competing pending round/dialog/editor command.
Queued Begin/Cancel, waiting U01/contact choices and an accepted Choice/Cancel
are supported. The bounded contact child and prepared prompt restore against the
independently restored world, process and random streams. Allocation and earlier
revelation/contact effects do not repeat; Veteran is still applied only after the
child completes. PendingPlayerCommand names the suspended editor command.
Earlier formats remain readable and terminal commands use the earlier applicable
profile, including OC2ONE06 when shared rate holds remain.

## Version 9: trusted destruction editor

OC2ONE09 preserves the five-block envelope and version-1 metadata through Call.
Append three signed i32 shared rate holds and one required pending destruction
command using the [OC2OWN12 encoding](native-owner-state-format.md#version-12-trusted-destruction-editor).
The metadata's existing player extension retains explicit automation bindings;
no scenario authority is introduced. Request/continuation binding, private reply
validation, bounded-search Proceed inputs and restoration semantics are shared
with the scenario owner. Earlier versions retain their existing layouts.

## Version 10: changed human/control identity

OC2ONE10 precedes the existing eight-byte layout discriminator (OC2ONE01–09 or OC2ONE11–13).
The five blocks and metadata follow that embedded layout unchanged. There is
one final SHA-256 over all preceding bytes, including both discriminators;
there is no nested checksum. This adds eight bytes to the envelope.

Use this envelope when the frontend is barbarian slot 0, the retained human
round/active-cycle observer differs from the current frontend, or terminal
command/notice history belongs to another civilization. The current frontend
still matches the saved local human and sole human membership (or no humans).
A former civilization's terminal commands retain their actor and must have a
controller older than the current frontend; they confer no current authority.
Notice histories remain civilization-scoped. Pending operations retain their
existing strict current-recipient rules. Restoring preserves the accepted-input
latch and existing round; it does not initialize the selected civilization's turn.

The decoder requires this envelope exactly for those extended states and rejects
an old-layout reinterpretation, unknown embedded layouts, trailing data and
invalid component bounds/checksums. Existing unchanged owners keep their older
encodings. Desktop task/view rebinding is a separate host responsibility.

## Version 11: Foreign Minister command

OC2ONE11 appends shared rate holds and one pending Foreign Minister command after
the base ordinary metadata. It retains queued submissions, prepared report
navigation, event permission and actual audience continuations, accepted replies,
effects and exact frontend/automation cursors. See the
[command layout and admission rules](native-foreign-minister-state-format.md#single-player-command-owners-oc2one11--oc2own15).
It requires human input and excludes competing pending work. The optional
OC2ONE10 control prefix continues to precede this mechanic discriminator.

## Pending High Council command

OC2ONE12 retains the explicit `council.open` command, including its prepared opinions,
selected dialogue and accepted reply. See the [council continuation format](native-council-state-format.md)
for its extension layout, validation and scope. Prior versions remain unchanged.

## Human start notices

[OC2TNT01](native-turn-notice-state-format.md) retains F04 invitation, nested council
and tutorial continuations through OC2ONE13/OC2OWN17/OC2HOT12. These versions
resume the existing round before human movement; older layouts are unchanged.

Pending F04 throne upgrades now use [OC2THR01](native-throne-state-format.md)
through OC2ONE14/OC2OWN18, retaining the original prompt and any accepted reply
without rerunning old-turn effects. Earlier byte layouts remain unchanged.

## Version 15: pending land move into a hut government choice

OC2ONE15 appends rate holds and one frontend-owned `unit.move` command to the
ordinary metadata. This narrow profile requires human input, no automations or
competing work, and iteration zero of an ordinary land arrival without a city,
destination unit, ocean origin or boarding. It resumes the actual common-finish
child; land entry, charge and relocation are already complete. Other pending
movement branches, except the version-16 window below, native scenario owners
and hotseat remain unsupported.

The extension uses the existing OC2OWN value encodings, in this order:

1. Rate holds; actor, request, descriptor, update and nullable accepted input.
2. Command call, displayed interaction and dispatcher diagnostic strings.
3. Movement unit, unit bound, answer, origin; local-human/work/attack flags;
   prompt and execute options.
4. Step owner, from/to, destination terrain (u8), direction and nullable
   destination owner. Land domain and absent destination unit/city are implicit.
5. Boarding flag, prior result, local-seen/unanimated flags, capture number;
   finishing unit and finish diagnostics. Ordinary arrival, land origin and hut
   presence are implicit.
6. Hut actor, point, nearest-city distance, redirect count, actual research grant
   and hut diagnostics. Scroll outcome 4, false single flag, zero step/default
   target and absent creation/window children are implicit.

The restored finish phase is Hut and hut phase is Scroll. The research grant
must retain an actual government choice; its recursive encoding is unchanged.
Call suffixes are `/0/finish`, `/hut` and the grant's existing `/scroll` scope.
Validation checks all implicit fields and parent/child identities. Accepted
choice 0/1 or cancellation is retained exactly once, with current frontend
authority. A waiting update must match the displayed interaction. Loading also
checks the active movement lease, live unit generation/owner/destination, removed
hut and already-known technology against the world before composing a candidate.
The host keeps the pending command and dialog attached to its ordinary Save path.

## Version 16: pending land capture at the required city report

OC2ONE16 uses the version-15 ordinary command/arrival header, with a city slot
immediately after the nullable destination owner. The destination owner must be
present and differ from the actor. Land domain, absent destination unit, ordinary
arrival, land origin and **no hut** are implicit. The same boarding/prior-result,
local-seen/unanimated, capture-number, finishing-unit and finish-diagnostic fields
follow. Its capture tail replaces the version-15 hut tail:

1. Current C09 number (i32), retained-events flag, original city name, restored
   flag, plunder (i32), nullable replacement city and capture diagnostics.
2. Required window's city target (slot and generation token) and displayed name.

The common finish is in Capture; C09 is in Production; the production child is
in Window. City, new owner, old owner and center derive from the step. Mode zero,
false incitement and the surviving city as RemainingCity are implicit; all other
children are absent. Calls derive as `/0/finish/capture` and `/production`.
Validation checks these operands before encoding. Parent Number is retained
separately because later notices may have replaced the original capture number.

The command retains the already prepared P06 report, city target, recipient and
single Close choice (0), plus an optional accepted close or cancellation. Loading
checks the live captured city generation, new owner and position alongside the
moving unit and active movement lease. It never recomputes the report, repeats
ownership/plunder/production changes, or replays charge and relocation. Closing
the report resumes remaining C09 work and the common movement finish.

This profile admits only the frontend-owned ordinary single-player arrival at
this window. Queued movement, other capture choices, espionage, automation owners,
hotseat and other capture branches remain excluded. Native scenario capture at
this window uses [OC2OWN19](native-owner-state-format.md#version-19-native-scenario-capture-at-the-required-city-report).
Version-15 bytes and earlier layouts are unchanged.
