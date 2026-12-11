# Native scenario engine owner: OC2OWN01–OC2OWN19

Version 1 persists `NativeScenarioOwnerState` at settled F04 human input,
including pending S02 scenario commands. It joins the independently specified
world/process, RNG, content archive and scenario command components with retained
Session, round and classic adapter metadata. It does not encode Lua VM stacks,
explicit task checkpoints, external presentation/device state or an enclosing
desktop save transaction. Those remain host responsibilities. A valid checksum
never authorizes a saved scenario grant.

Version 2 adds an ordinary S02 turn-entry event awaiting text acknowledgment,
including a reply accepted but not yet executed. Settled-input saves continue to
encode as version 1, preserving its exact field order and readability. Nested
mechanic decisions remain outside version 2. Version 3 adds a suspended
GiveTechnology action and its V03/V05 government, emissary or intelligence choice,
including a recursively admitted Great Library grant. Other nested mechanics,
turn stages and arbitrary name callbacks remain outside this checkpoint profile.

## Envelope

All integers are little endian. An eight-byte ASCII OC2OWN01–12 or OC2OWN15–19 mechanic
discriminator, optionally preceded by OC2OWN14 and then OC2OWN13, is followed by
six blocks in this order. Each block is an i32 byte length followed
by exactly that many bytes. A final SHA-256 covers everything preceding it.
Trailing bytes are invalid.

| Block | Contents | Maximum bytes |
| --- | --- | --- |
| World | Exact OC2WLD01/OC2WLD02 process/world container | `NativeWorldCodec.MaximumBytes` |
| Gameplay RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Presentation RNG | `openciv2-random-checkpoint/2` | 16 MiB |
| Content | OC2PACK1 source archive | `ContentArchiveCodec.MaximumBytes` |
| Commands | OC2CMD01 scenario state, or zero bytes if authority was never used | 32 MiB |
| Metadata | Fields below | 64 MiB |

The complete size limit is the sum of these six maxima plus 80 bytes (72 for
version 13 without edited events; 64 for versions 1–12). Decode
checks outer and world-container integrity, decodes the content/RNG/command
components and validates metadata. The caller may explicitly increase the RNG
replay limit; the default is one million draws. Full world schema and executable
binding checks run during `RestoreNativeScenarioOwner`, when the host supplies
matching bindings. Envelope decode neither creates a session nor executes rules,
setup, events, commands, tasks or RNG draws. It copies input storage.

## Metadata

The version 1 root sequence is:

1. `SinglePlayerOwnerState` (required): frontend identity and counters, terminal
   player command history, queued updates and effect-delivery cursors, private
   notices, prepared city and advisor reports.
2. `ClassicFileSnapshot` (required): paths and selection scratch, starting
   positions, layout/cursor, opaque record/map data and imported event bytes.
3. `SinglePlayerInputState` (required): accepted-input latch and retained round,
   human phase and optional active-unit-cycle locals.
4. `NativeEventBindingState` (required): source owner/receipt, ordered authored
   event IDs and the original rule definitions/civilization names used to bind
   them. These inputs remain distinct from mutable live rules/names.
5. Initial `GameRuleIdentity` (required).
6. Live `GameRuleIdentity` (required).
7. `PreferenceSnapshot`, including opaque imported ordinary preference fields.
8. Scenario ID (required string).
9. Retained call scope (required string).
10. Scripts-enabled flag.
11. Activated script IDs (required string list). This records identity, not task
    phase/data or a promise that a script has resumed.

The closed [v1 field schema](native-owner-state-schema.json) lists every admitted
type and member in wire order. The checked-in codec uses explicit reads/writes;
CLR layout, reflection, assembly names and arbitrary type activation do not
participate in decoding. Adding or changing a field/tag requires an explicit format version
discriminator, not a silent reinterpretation of this schema. The option-record
version below is local to that record; outer owner/mechanic discriminators keep
their existing meaning.

- Primitive integers use their stated System width. Signed integers preserve
  two's-complement bits. Boolean values and nullable-value presence use u8 0/1.
- Enums use their specified underlying integer type. Domain checks apply to
  Session authority and command lifecycle; opaque classic scalar values are
  retained without gameplay normalization.
- Strings use i32 UTF-16 unit count then u16 units. `-1` is null; other negative
  lengths are invalid. NUL, supplementary pairs and lone surrogates survive.
  Maximum string length is 65,536 units.
- Lists use i32 element count then elements. `-1` is null; other negative lengths
  are invalid. Maximum count is 1,048,576, also bounded by remaining bytes and the
  metadata budget. Required lists and reference elements cannot be null.
- Reference records use a u8 presence flag followed by members. Value records
  contain members directly. A member marked optional may be null; required
  members and root records reject missing data. Nullable value types use a
  presence flag before the underlying value.
- Inline arrays contain their fixed number of elements, without a count.
- `CommandValue` and `AdvisorReport` use u8 tags: 0 is null; tags 1 onward follow
  their schema's ordered variants. The selected concrete reference record then
  uses its own presence flag and fields. Unknown tags are invalid. The format
  includes ten advisor report alternatives and complete city report facts;
  restoration must not recompute them.
- Original event-binding `RuleDefinitions` use a presence flag and length-prefixed
  OC2PRC01 carrier. Only the definition tables/behavior tree are populated;
  all other process fields have default values and executable bindings are
  absent. Decode requires exact re-encoding of this carrier, rejecting unrelated
  process data. This shares the bounded rule-tree codec with live process state.

## Casualty report alternative

Advisor report discriminator 10 explicitly adds `CasualtyReport`; existing tags
0–9 retain their exact payloads. Older readers reject tag 10 rather than treating
it as an aggregate military-loss report. The concrete record has a required
presence byte, required list of `CasualtyRow`, then the existing required heading.
Each row has a required presence byte followed by record index i32, unit type i32,
required name string, year i32, optional formatted date string, MapPoint, opponent
color i32 and required stored opponent name string. The list contains 0–299 rows
with unique ring indices 0–299. No world casualty ring or outer mechanic encoding
changes. A saved report restores its captured display without recalculation;
explicit refresh prepares a new snapshot from the restored actor's history.

## Versioned interaction options

`InteractionOption` uses a local u8 version discriminator: 0 is absent, 1 is the
original text-only record, and 2 is an illustrated record. Version 1 retains its
exact `Value` i32, `Label` string and `Detail` string encoding. Version 2 writes
those same three members, then `RuleIllustrationKind` i32 and illustration index
i32. Kind 0 is a technology category/epoch index (0–19, category × 4 + epoch),
kind 1 is a unit slot (0–61), and kind 2 is a building/wonder slot (1–66).
Unknown record versions, kinds and out-of-range indices reject. The illustration
is required in version 2; version 1 retains null rather than recomputing metadata.
Writers use version 1 when metadata is absent, so legacy records round trip exactly.
Older readers reject version 2 at the former boolean discriminator.

The shared codec applies this local version to scenario, ordinary single-player
and hotseat owner metadata, including nested contact/research questions and
retained updates, and the OC2CMD02/03 nested mechanic records that share this codec.
World/content payloads and the outer command/save/owner layouts do not change. An illustration identifies public artwork only; it never changes
an offered value, command authority or reply admission. Research preparation
captures classification once, and native restoration retains it without rerunning
rules or looking up the displayed name.

## Versioned advisor text

`AdvisorHeading` and `TopCityRow` each use a local u8 discriminator: 0 absent,
1 the original record, and 2 the record with captured presentation text. Version 1
retains its exact original members, including the raw heading year and top-city
wonder IDs. Version 2 appends the following required fields:

- `AdvisorHeading`: `DateText`, a string formatted when the report was prepared.
- `TopCityRow`: civilization name string, then a counted list of wonder-name
  strings in the same order as `Wonders`. The two lists must have equal counts.

Unknown versions, absent required text/lists, and unequal wonder/name counts
reject. Writers choose version 1 when the corresponding metadata is absent;
old records re-encode exactly and never acquire names or dates from live rules
during restoration. Date text may be absent when the installed date labels were
unavailable. Present empty strings remain present content. The same codec serves
scenario, ordinary and hotseat owners. No outer envelope or command format changes.
Old readers reject version 2 at the former boolean discriminator.

These fields describe existing public identities and calendar values. They add
no game operation, disclosure authority, RNG draw or new gameplay audit input.
The owner integrity hash covers the retained text. Existing automation JSON keeps
its numerical year, civilization slots and wonder IDs unchanged.

## Version 2 pending round extension

Version 2 preserves every base field encoding. Root field 3, `SinglePlayerInputState`,
is absent (u8 zero), and a required `PendingRoundCommand` record follows activated
script IDs. Version 1 requires input state and has no extension. Changing only the
magic cannot turn one boundary into the other. The
[extension schema](native-owner-round-state-schema.json) defines all added fields
in wire order; enum widths there override their CLR underlying widths.

The extension retains the command actor, request, exact descriptor, current update
and committed effects, optional accepted input, and the explicit round/turn-entry/
trigger/dispatch stack. It stores no VM, delegates or execution factory. A current
text acknowledgment must match its private interaction exactly. Its original
interaction and command IDs remain live after restore. An accepted choice or
cancellation instead has Pending status, no current interaction and exactly one
queued input. A prior local controller may remain as an accepted reply's provenance
after revocation; restoring it does not create a lease. Text acknowledgments have
no timeout/default policy, so this extension does not admit queued timeout inputs.

The pending round command is excluded from terminal player history. Its round call
must match the owner's retained call and completed-round counter. Other pending
player/scenario commands, extra active player bindings and extra world pins reject
capture. Scenario authority/history can coexist, but its separate OC2CMD01 ready
queue contains only scenario work. The complete owner saves the player input
separately. Runtime counters, saved update queues and delivery cursors span both
command components.

Restore stages a fresh owner, restores scenario history/authority, and recreates
the round command wrapper with its existing segment. It does not rerun admission,
End Turn mutations, execution factories, global/outcome processing, earlier event
passes, text preparation or media. The saved stop-request flag survives graph
construction. Queueing or pumping the saved input remains a later host action.

## Version 3 nested technology extension

Version 3 uses the same six-block envelope and pending-round root sequence as
version 2. It is required only while the dispatch phase is Technology (u8 tag 4).
The [extension schema](native-owner-round-state-schema.json)'s `OC2OWN03` section
specifies two conditional fields: the required `ScenarioGrantState` immediately
after dispatch Text, and the required prepared `InteractionSpec` after the
trigger adapter's CompletionPublished flag. There are no added fields in version
1 or 2. A version/boundary mismatch rejects even with a valid checksum. After the
grant reaches later event text, the owner again emits version 2; settled human
input emits version 1.

The S02 child retains event identity, call, admission/result and the V03 state.
V03 retains arguments, phase, first-discovery flag, government/reception child,
recursive Library child and diagnostic messages. Government and emissary snapshots
are the explicit owned Core states. Reference records use the usual presence flag;
emissary decision tags use inline payloads (0 absent, 1 reception, 2 intelligence),
and speaker records are inline. Government values are i32; the two phase enums
are u8. Nullable focus uses u8 presence followed by the existing MapPoint encoding;
nullable acceptance uses u8 presence then u8 Boolean. No CLR/iterator state is saved.

A maximum of 64 grant nodes bounds both reading and writing. Validators reject
transient execution phases, missing or competing children, invalid identities,
and inconsistent parent/child arguments or call scopes before restoration. The
already resolved recipient and advance are retained even if live event fields or
alive flags later change. The dispatcher resumes after GiveTechnology, then reads
later action flags live and publishes Consumed only after the event completes.

The prepared private interaction is retained independently of the core decision,
including after its reply is accepted. This preserves displayed names and report
content; restoring or polling cannot prepare an intelligence report or evaluate
stance again. It must belong to the actual leaf decision's observer and the sole
frontend. Its choices must match that decision. Pending delivery must match this
saved interaction exactly. Accepted choice/cancel input retains its provenance and
is validated against the saved choices before being queued once. The desktop
profile currently has no deadline/default, targeted object, text input or embedded
city/history report at these boundaries, so timeout and those payloads reject.
Cancellation retains the round owner's existing stop request while the event
finishes; it does not undo already applied actions.

## Version 4 player automation extension

Version 4 explicitly retains one or more ordinary automation leases alongside the
single frontend. It uses the same eleven base fields, then the nullable
`PendingRoundCommand` from versions 2/3 (including its presence byte), followed by:

| Field | Encoding |
| --- | --- |
| Frontend submission cursor | u64; zero if never submitted |
| Automation count | i32, 1–128 |
| Each automation, ordered by controller ID | Required `ClientIdentity`; u64 submission cursor; required `CommandUpdate` list; required `(CommandId, i32)` effect-delivery cursor list; i32 dropped-production count; i32 production count (0–32); production entries |
| Each production entry | `CommandCorrelation`, u64 revision, `CityTarget`, i32 item; inline with no presence byte |
| Pending player dialog | u8 presence; if present: required `CommandActor`, `CommandRequest`, `CommandDescriptor`, `CommandUpdate`; nullable `OperationInput`; u8 started flag; u64 capture-clock milliseconds |

Existing named types retain their version 1 or pending-round encoding. The
submission cursor is the last ID submitted through that lease, including rejected
admission. Each lease keeps its own unread updates, delivered-effect cursors and
bounded production notifications, including the dropped count. A production
notification can outlive its retired cause command or city lifetime; restoration
does not resolve it into a new live target.

Exactly one input boundary is required: settled human input or a supported pending
round. At settled input, one ordinary `ui.dialog` may be unstarted, awaiting its
private interaction, or holding an accepted choice/text/cancel/timeout. A pending
player dialog cannot compete with a pending round or scenario command. Its actor
must be one of the explicitly saved automation leases. Its descriptor, authored
specification, private interaction and accepted input must agree. Remaining
deadline time is restored relative to the supplied clock; an expired deadline
stays expired. Accepted input is queued once without displaying the prompt again.
An ordinary automation controller may cancel a same-player dialog, including
before its first display; it still cannot answer the authored choice. Unstarted
cancellation retains the queued Cancel input with `Started = false`.
Other in-flight ordinary gameplay commands and player-task replay recording
remain outside this version's capture boundary.

The host enumerates **all** active automation identities for capture and explicitly
approves the same ordered identities for restoration. Missing, foreign, duplicate,
non-player, non-automation or overlapping scenario authority rejects. Returned
player capabilities retain their exact identities and submission cursors; the
host separately reconciles each explicit task checkpoint against its restored
lease and retained results before installation. Decoding or restoring the engine
does not start an interpreter. Default capture still refuses extra bindings, and
default restoration refuses images containing player authorizations. Version 4
requires at least one automation; versions 1–3 retain their exact encodings.
Older images did not store a frontend submission cursor. Their restore derives a
lower bound from retained frontend commands (including a pending round), or zero
when none remain. A subsequent newly started player task can then capture version
4. Only version 4 promises preservation of the exact cursor across retired records.
Full desktop player-task composition, hotseat task persistence and VM stacks are
not supplied by this engine format.

## Admission and installation

Metadata must describe one local player frontend. IDs and command/interaction
counters, player requests/descriptors, private prompt recipients,
scenario authority/counter agreement, command references and delivery cursors are
checked. Duplicate command/report/notice/opaque-record keys are invalid. Round
and human-input bounds use the actual continuation validators. Opaque region and
civilization backing lengths are checked; restored maps additionally validate
allocation-specific lengths against the restored world.

Scenario authorizations are derived from the decoded OC2CMD01 component, never
inferred from the archived script list. The trusted host must explicitly approve
them, then stage a separate owner using `RestoreNativeScenarioOwner`. That join
checks content/rule/event identity, rebinds opaque bytes to fresh lifetimes and
restores retained commands without replaying effects. Failures discard the
candidate. The host must restore task and presentation state before installing
it as a complete desktop continuation. The desktop task envelope may carry either owner version. All declared tasks must
still be at a supported checkpoint; coroutine and scripted autosave guards remain.

These are native engine persistence contracts. They do not redefine classic
F06 bytes or establish independent original-game compatibility evidence.


## Version 5 turn-event creation extension

OC2OWN05 is required while the pending turn-entry dispatch is Creation (u8 tag 5).
It retains the version-02 six-block envelope and required pending-round root.
Dispatch stores an i32 byte count and complete OC2CON01 scenario-creation root
immediately after Text; the child has its own checksum and 8 MiB limit. The
trigger adapter stores its required prepared InteractionSpec after
CompletionPublished, just as technology does in version 3. These conditional
fields are specified in the [extension schema](native-owner-round-state-schema.json).

After PendingRoundCommand, a canonical Boolean indicates whether the OC2OWN04
player extension follows. True requires at least one ordinary automation binding;
false adds no extension. This preserves both sole-frontend and joint player-task
owners without changing older metadata. Versions 1–4 reject creation; version 5
rejects other dispatch phases. After creation reaches later text, normal version
selection resumes (2, or 4 with player bindings).

Core validation ties the child to its event identity, invocation and actual
contact/revelation state. The prepared prompt must match the nested decision's
recipient, ordered choices, options and cancellation policy, and the sole
frontend. Accepted replies retain the existing round authority checks. Restoring
or polling does not allocate another unit, repeat revelation, regenerate an
intelligence report or consume an event. Veteran/home and later action fields
retain their specified live reads; final JustOnce consumption remains late.
Decision-free creation scheduler slices remain outside owner capture.


## Version 6: retained trusted technology editor

OC2OWN06 uses the same six-block envelope and base metadata as version 1.
It requires the ordinary human-input state and one pending trusted technology
command. No pending round or player dialog may coexist. Immediately after
ActivatedScripts, store the version-4 player extension (allowing zero automation
bindings), then the technology command below. The frontend cursor is exact even
without automation. Existing versions retain their encodings.

The technology command stores the existing Actor, CommandRequest,
CommandDescriptor, CommandUpdate and nullable OperationInput encodings in that
order, followed by a canonical Boolean for the retained operation. A false value
means an admitted edit awaiting Begin or an accepted pre-execution Cancel. A true
value is followed by:

| Field | Encoding |
| --- | --- |
| Selected civilization | i32, 1–7 |
| Selected advance | i32, 0–99 |
| All-knowledge action | canonical Boolean |
| Invocation call | existing required UTF-16 string |
| Phase | u8: 1 = GrantOne, 2 = GrantAll |
| Next advance | i32, 0–99 |
| Grant child | nullable recursive ResearchGrantState, same layout/depth limit as version 3 |
| Presentation failures | existing required owned string list |
| Prepared interaction | existing nullable InteractionSpec |

The child and prepared interaction must either both exist or both be absent.
Without a child, only GrantAll with a nonzero next advance and exactly one queued
Proceed is valid. With a child, retain either the addressed waiting interaction
or one accepted Choice/Cancel; the prepared prompt is preserved in both cases.
The core child must match the selected civilization, current advance, source zero,
non-skipping grant and invocation path. The outer invocation is
`editor-technology/{session}/{command}` and each child appends `/grant/{advance}`.
The request operands, descriptor, owner authority, private recipient, cursor,
queue and prompt choices are cross-validated. Terminal results are not stored in
this extension; they use the existing terminal command history.

Restoration reconstructs the actual V03 operation on the matching saved
world/process/RNG. It does not replay completed grants, regenerate prepared
intelligence, choose the bulk branch again, consume accepted replies or issue
player/scenario editor authority. The resumed command remains owned by the saved
frontend and uses the existing recipient-scoped reply lane.


## Version 7: retained trusted research choice

OC2OWN07 keeps the six-block envelope and version-1 base metadata. After
ActivatedScripts it stores the version-4 player extension (allowing zero
bindings) and exactly one pending trusted research-choice command. Human input
must be present; no pending round, technology edit or player dialog may coexist.
The frontend submission cursor is exact, including rejected later submissions.
Older versions retain their layouts.

The command begins with the existing Actor, CommandRequest, CommandDescriptor,
CommandUpdate and nullable OperationInput encodings. A canonical Boolean marks
whether execution has begun. False permits only queued Begin or pre-execution
Cancel, with no interaction or committed effects. True is followed by:

| Field | Encoding |
| --- | --- |
| Selected civilization, forced selector | i32 each; civilization 1–7, forced exactly 1 |
| Invocation call | required UTF-16 string, `editor-research/{session}/{command}` |
| Started | canonical Boolean, true |
| Recommendation | i32, -1–99 |
| Finished | canonical Boolean, false |
| Result | i32, -1 |
| Choice | presence Boolean; civilization and recommendation i32, HasInvention and AlternatePosition Booleans, options below |
| Goal | presence Boolean; civilization, ExcludeCurrent and OtherCivilization i32, category u8, Completed Boolean, decision below |
| Direct encyclopedia | presence Boolean; civilization i32, topic u8, identity i32 |
| Recipient | existing ParticipantId |
| Prepared interaction | existing nullable InteractionSpec, required for started selection |

Exactly one of Choice, Goal and Direct encyclopedia is present. A goal must have
matching civilization, ExcludeCurrent=0, OtherCivilization=0, Completed=false and
a pending decision. Research topics use the existing enum ordinals: Advance=0,
Unit=1, Improvement=2. Each options list is an i32 count (0–100), followed by
identity i32, required name string, nullable FutureNumber i32, nullable prerequisite
i32 and nullable prerequisite-name string. Nullable integers use the frozen
presence-Boolean/value encoding. Core validation further restricts options to the
owning decision's domain, including nonempty selectable lists and at most 99 path
entries.

A goal decision starts with a u8 tag:

| Tag | Following fields, in order |
| --- | --- |
| 0 | None; rejected for a pending owner |
| 1 | civilization i32, category u8, Icons Boolean, options, i32 count (0–3) and u8 other categories |
| 2 | civilization i32, category u8, identity i32, required name, prerequisite i32, required prerequisite name |
| 3 | civilization i32, topic u8, identity i32 |
| 4 | civilization i32, goal i32, required name, Stealing Boolean, path options |

State, request, command call, frontend authority, recipient and prepared choice
values are cross-validated. Waiting commands retain their addressed interaction;
accepted replies retain the prepared prompt plus one offered Choice or permitted
Cancel. Reply authority is checked separately from the selected civilization.
This permits editing an AI civilization without granting it the frontend's private
interaction. Automation bindings and their delivery queues retain the existing
explicit host admission requirements.

Restoration constructs the actual V03 selector and nested goal operation against
the saved world/process/RNG. It neither rerolls the recommendation nor rebuilds
prepared text, consumes a queued reply, runs setup events or grants editor client
authority. PendingPlayerCommand identifies this command for frontend attachment.
Terminal commands return to the ordinary terminal history format.


## Version 8: retained trusted research completion

OC2OWN08 keeps the six-block envelope and version-1 base metadata. After
ActivatedScripts it stores the version-4 player extension (allowing zero
bindings) and exactly one pending trusted research-completion command. Human
input is required; pending rounds, player dialogs, technology edits, research
choices and scenario work cannot coexist. The frontend cursor is retained exactly,
including rejected later submissions. Older versions keep their original layouts.

The command starts with existing Actor, CommandRequest, CommandDescriptor,
CommandUpdate and nullable OperationInput values. A canonical Boolean marks the
presence of a retained completion. False permits only queued Begin or cancellation
before execution, with no interaction or effects. True is followed by:

| Field | Encoding |
| --- | --- |
| Civilization, source | i32 each; civilization 1–7, source exactly 0 |
| Invocation call | required UTF-16 string, `editor-research-completion/{session}/{command}` |
| Phase | u8: InitialChoice=1, Grant=3, FinalChoice=4, Government=5 |
| Completed advance | i32; negative for InitialChoice, otherwise 0–99 |
| Finished | canonical Boolean, false |
| Result | existing nullable i32, absent |
| Selection | presence Boolean followed by the version-7 selection fields from Civilization through Direct encyclopedia, omitting Recipient/Prepared |
| Grant | existing nullable recursive ResearchGrantState encoding from version 3 |
| Government | existing nullable ResearchGovernmentState encoding from version 3 |
| Presentation failures | existing required list of required strings |
| Recipient | existing ParticipantId |
| Prepared interaction | existing nullable InteractionSpec, required |

Exactly the phase's selection, grant or government child is present. Selection
uses forced=0 and the matching `/initial` or `/next` call, with its actual goal
child and retained recommendation. Grant uses source=0, skipPedia=false and the
matching `/grant` call. Government refers to the completed advance, regardless
of the next selected research. Core validation also checks child identities,
phase consistency and failure-message ownership. The shared selection encoding
is unchanged for version 7.

Request, call, frontend authority, recipient and prepared choices are validated
together. A waiting record retains the matching addressed interaction. An
accepted reply retains the prepared prompt plus one offered Choice or permitted
Cancel. Ordinary research choice excludes explicit None and cancellation;
nested dialogs retain their own semantics. Player automation bindings, delivery
queues, accepted reply sources and existing scenario authority use their previous
admission requirements. Decode is inert and grants no new authority.

Restore rebuilds the real completion, selection/grant/government children and
prepared prompt against the saved world/process/RNG. It does not repeat grants,
notices or recommendation draws, consume queued replies, run setup events or
rebuild an existing reference page. PendingPlayerCommand identifies the command
for frontend attachment. Completed commands use ordinary terminal history.
Native-scenario replay may start at any of these retained boundaries.


## Version 9: government decisions and shared rate holds

OC2OWN09 retains the six-block envelope and version-1 metadata through
ActivatedScripts. Its tail is the existing nullable pending-round encoding,
the version-4 player extension (allowing zero bindings), and a government
extension. The player extension preserves the exact frontend submission cursor,
automation authorities and delivery queues. Existing scenario authority remains
independently validated; a pending government command cannot coexist with other
pending operations or scenario work.

The government extension stores three signed i32 shared hold flags, in tax,
science, luxury order. Four canonical presence Booleans follow, each immediately
followed by its payload when true: technology command (version 6), research choice
(version 7), research completion (version 8), government selection (below).
At most one editor command may be pending. Nonzero shared holds or a pending
government selection are required for this version; older layouts remain unchanged.
The extension can retain holds at settled input, a supported round event, or an
existing player/editor decision without changing that continuation's encoding.

A government command uses the existing Actor, Request, Descriptor, Update and
nullable OperationInput fields, then a presence Boolean for its selector.
Without a selector, only queued Begin or pre-execution Cancel is valid, with
no committed effects. A present selector stores:

| Field | Encoding |
| --- | --- |
| Civilization, recipient, unrestricted | i32 (1–7), ParticipantId, canonical Boolean (true) |
| Shared holds | Three signed i32 values matching the owner's holds |
| Prepared government choices | Existing InteractionSpec; required, offering 0–6 |
| Selected government | i32; -1 before selection, otherwise 1–6 with a rate child |
| Rate child | Presence Boolean, then the fields below |

The rate child stores DuringTurn (Boolean, false), civilization (nullable i32),
recipient (nullable ParticipantId), three signed shared hold flags, and a draft
presence Boolean. The required draft stores cap i32, preferred and selected
Tax/Science/Luxury i32 triples, draft hold i32 triple, and a limit-warning Boolean.
Next are preview Tax/Upkeep/Science and DiscoveryTurns (four i32 values), Menu,
Government, LiveTax and LiveScience (four i32 values), then the required prepared
InteractionSpec. Negative prepared luxury and full-width imported hold flags keep
V02's supported domain; they are not normalized during decoding.

The selector and child identities, government, shared holds, draft cap and rates,
menu and offered choices are validated together. Waiting updates must match the
active prepared prompt (rate child when present, otherwise government selector).
Accepted replies retain exactly one offered Choice or permitted Cancel and its
validated participant/controller source. Unstarted, selected-without-child,
foreign-recipient and inconsistent shared-hold records reject. Decode is inert.
Restoration retains committed effects and prepared text and consumes no reply or
RNG draw. Native-scenario replay may begin at queued, waiting or accepted-input
boundaries. Shared holds also persist after the command is terminal, affecting
later ordinary rate decisions.


## Version 10: ordinary player rate editing

OC2OWN10 retains the six-block envelope and base metadata through ActivatedScripts.
Append the version-4 player extension (exact frontend cursor and 0–128 automation
bindings), three signed i32 shared holds in tax/science/luxury order, and one
required pending rate-edit command. No pending-round field is appended; human
input is required and another pending player/editor/scenario command is rejected.
Existing terminal scenario authority may coexist. Older layouts are unchanged.

The rate command stores Actor, Request, Descriptor, Update, nullable OperationInput,
a canonical rate-state presence Boolean, and the version-9 rate-child encoding
when present. The descriptor must be the registered `civilization.rates.edit`;
the actor must be the frontend or an explicitly retained player automation for
the current participant/civilization. Its exact submission cursor cannot predate
the command. Accepted reply sources and private delivery identities are validated
against the owner and scenario authority.

Without rate state, only queued Begin or pre-execution Cancel is permitted, with
no effects or prompt. With state, DuringTurn is false and civilization/recipient
are absent, preserving normal player-phase routing. A draft and prepared prompt
are required; shared holds match the owner. Waiting updates exactly match the
prepared prompt. Accepted input is one offered Choice or permitted Cancel, with
no text. Rate/menu/cap/live-baseline validation is shared with the actual decision.

Restoration creates the actual scoped player action and its outcome/input tail,
installs holds first, and restores effects, prepared text and accepted input
without pumping commands or repeating previews. An already completed rate child
waiting in a separate end-game outcome cannot use this profile. Native-scenario
replay can begin at each supported rate boundary. Terminal commands return to the
earlier applicable profile, retaining nonzero shared holds through OC2OWN09.


## Version 11: trusted unit-creation editor

OC2OWN11 retains the six-block envelope and base metadata through ActivatedScripts.
Append the version-4 player extension, three signed i32 shared rate holds in
tax/science/luxury order, and one required pending unit-creation editor command.
Human input is required. No pending-round field is appended, and competing
player/dialog/editor/scenario work is rejected; terminal scenario authority may
coexist. Earlier version layouts are unchanged.

The command stores Actor, Request, Descriptor, Update, nullable OperationInput,
and a canonical continuation-presence Boolean. The descriptor is the trusted
`editor.unit-creation` definition, with owner, type, X, Y, Veteran, ShowObsolete
and IgnorePrerequisites encoded by its command arguments. Admission ownership
must be the frontend's current participant/civilization/controller. No descriptor
from a file registers this command on player or scenario clients.

A present continuation stores its Call string, an i32-length bounded OC2CON01
unit-creation block (root kind 2), then the required prepared InteractionSpec.
Its parent phase is Creation, result absent, and accepted edit reconstructed from
the validated request. U01's owner/type/position and call must match that edit.
The actual contact leaf determines the private observer and valid choices. A
waiting update must match the prepared prompt exactly. An accepted input is one
offered Choice or permitted Cancel, with no text and valid reply authority. No
continuation means only queued Begin or pre-execution Cancel, with no effects or
prompt. Shared holds, exact submission cursors and private delivery queues are
retained even when no player automation is bound.

Restoration binds the real U01/contact graph after shared holds are installed,
without allocating, revealing, preparing a report, consuming a reply or writing
Veteran again. Veteran remains the parent completion step after contact returns.
PendingPlayerCommand exposes this retained command to desktop attachment.
Native-scenario replay can start from any of these supported boundaries. Terminal
commands return to the earlier applicable owner format, preserving nonzero holds.

## Version 12: trusted destruction editor

OC2OWN12 retains the six-block envelope and base metadata through ActivatedScripts.
Append the version-4 player extension, three signed i32 shared rate holds in
tax/science/luxury order, then one required pending destruction command. Human
input is required; there is no pending-round field. Other pending player,
scenario or editor work cannot coexist. Terminal scenario authority and explicitly
authorized player automation retain their separate ledgers.

The command stores Actor, Request, Descriptor, Update, nullable OperationInput,
and a canonical continuation-presence Boolean. Its trusted `editor.destruction`
request contains civilization-selection Boolean, owner, X and Y. Civilization
selection requires owner 1–7 and a zero cursor; stack removal uses owner zero and
the accepted cursor. The actor must be the owning frontend. File descriptors do
not register editor capabilities for player or scenario clients.

A present continuation stores an i32-length bounded OC2CON01 destruction block
(root kind 5), then a nullable prepared InteractionSpec. Its request, correlation
call and candidate budget (64) must match the admitted command; Initial and
Completed phases are not retained operations. Without a continuation, only queued
Begin or pre-execution Cancel is admitted, with no effects or prompt. A private
choice requires the owning participant and exact prepared prompt. Accepted Choice
or permitted Cancel retains its reply authority and is consumed once. A search
without a prompt requires Pending status and exactly one source-free Proceed
input; it cannot acquire an arbitrary reply or cancellation during restoration.

Restoration binds the actual lifecycle and an inert recreation factory. It does
not repeat human-membership changes, city/unit removal, elimination history,
recreation entry or report preparation. Shared holds, exact submission cursors
and private deliveries remain owned. PendingPlayerCommand exposes the command
for desktop attachment. Replay can start at queued, waiting or accepted-input
boundaries. Completed receipts use the earlier applicable envelope.

## Version 13: changed human/control identity

OC2OWN13 precedes the existing eight-byte layout discriminator (OC2OWN01–12).
The six blocks and metadata retain that embedded layout. One final SHA-256
covers both discriminators and all blocks; no inner checksum is added. The
maximum envelope allowance increases by eight bytes, with unchanged block limits.

This envelope is required exactly when the frontend uses barbarian slot 0,
the retained human round/active-cycle observer differs from the current frontend,
or terminal command/notice history belongs to another civilization. A former
civilization's terminal command retains its original actor and must have a
controller older than the current frontend. Notice histories stay scoped by
civilization. Scenario authority continues to bind the same participant with
its current civilization; pending private decisions keep their existing current-
recipient checks. Rebinding revokes ordinary player leases, not scenario grants.

The embedded discriminator composes the existing pending-operation/player/rate
extensions. Original round counters and selection state, accepted-input latch,
world and RNG survive restoration without a new turn. Removing the control
prefix and resealing, unknown embedded layouts, trailing bytes and invalid
bounds/checksums reject. Unchanged owners retain their existing encodings.

## Version 14: edited event bindings

OC2OWN14 is an outer prefix for an owner whose native events have accepted editor
bindings. It precedes the optional OC2OWN13 control prefix and then the existing
OC2OWN01–12 or OC2OWN15–19 mechanic discriminator. The six blocks and final integrity hash remain;
the hash covers every prefix. In the metadata's NativeEventBindingState, append
a nonnegative i32 count immediately after CivilizationNames, followed by that
many nullable UTF-16 strings using the existing text encoding. The count must
match Events and be at most 4,096. Each non-null string names a declared audio
resource; null explicitly chooses classic wave lookup. IDs and media are validated
again when staging the restored world. The source owner/receipt and captured
rules/names stay intact. Removing the prefix cannot downgrade the extra metadata.
Owners without edited bindings continue to use their historical encodings.
This profile retains completed edits, not an open editor transaction.

## Version 15: Foreign Minister command

OC2OWN15 uses the base scenario owner metadata followed by the player extension,
shared rate holds and one pending Foreign Minister command. The player extension
is present even with no automation and retains the exact frontend cursor. Human
input is required; competing pending work is rejected. See the
[command layout and admission rules](native-foreign-minister-state-format.md#single-player-command-owners-oc2one11--oc2own15).
OC2OWN14 edited-event and OC2OWN13 control prefixes retain their existing order.
Captured reports and nested decisions resume without repeating appraisals, event
actions, Contact publication or gifts; an accepted reply remains queued once.

## Pending High Council command

OC2OWN16 retains the explicit `council.open` command, including its prepared opinions,
selected dialogue and accepted reply. See the [council continuation format](native-council-state-format.md)
for its extension layout, validation and scope. Prior versions remain unchanged.

## Human start notices

[OC2TNT01](native-turn-notice-state-format.md) retains F04 invitation, nested council
and tutorial continuations through OC2ONE13/OC2OWN17/OC2HOT12. These versions
resume the existing round before human movement; older layouts are unchanged.

Pending F04 throne upgrades now use [OC2THR01](native-throne-state-format.md)
through OC2ONE14/OC2OWN18, retaining the original prompt and any accepted reply
without rerunning old-turn effects. Earlier byte layouts remain unchanged.


## Version 19: native scenario capture at the required city report

OC2OWN19 admits a frontend-owned land arrival into a surviving city, after its
S02 capture events and production repair have finished and while the required
P06 report is open. Earlier attack, technology and scenario-text decisions remain
outside this arrival profile. It retains the normal scenario archive, exact event
bindings/runtime state, declared variables, terminal scenario commands and grants.
No active scenario command or ordinary automation owner may compete with the move.

After the base metadata and activated scripts, write the player extension (which
must have no automation owners), followed by the same rate-hold and capture-arrival
extension specified for [OC2ONE16](native-single-player-owner-format.md#version-16-pending-land-capture-at-the-required-city-report).
The ordinary arrival, capture and production-child identities and validation apply
unchanged. The frontend submission cursor is exact. The owner reports this move
as `PendingPlayerCommand` so the desktop reattaches its retained city dialog.

Waiting and already accepted Close/Cancel inputs survive once. Restoration checks
the moving unit and captured city's generations, ownership and locations, and the
movement lease, before composing the candidate. It restores the prepared report
without rerunning its calculation, capture effects, events, charges or movement.
Completed one-shot event state and both RNG streams remain part of the saved owner.

The existing OC2DSK01 task/view and OC2DSK03 resource envelopes can contain this
version without a format change. Their normal host approval rules still apply.
Native scenario hut choices, other movement/capture branches, hotseat and player
script-owned movement remain unsupported; all earlier owner layouts stay unchanged.
