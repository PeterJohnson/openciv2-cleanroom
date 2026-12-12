# Host-issued scenario client

This document describes the implemented
profile. Shared [Lua task dispatch](automation.md#scenario-profile-api-1) now
uses this client; declared desktop package activation is implemented. Durable
choices/grants and native replay are implemented for the checkpoint profiles
below. Declared hotseat authority now survives private access and normal handoffs;
desktop hotseat step hosting and OC2DHT03 continuation are integrated.
Gameplay uses S02's existing actions. The capability, page and operation
names are engine API design, not classic file or wire requirements.

## Activation and lifetime

`SinglePlayerGame.BindScenario(scriptSha256, apiVersion, grant)` explicitly enables
authority for a ready native scenario owner between commands. It takes the
scenario identity from the selected package, a lowercase SHA-256 script identity,
and API version 1. No script is discovered, loaded or executed by this method;
the trusted host must supply its verified identity. Session keeps its underlying
lease factory internal so this initial activation always passes through the
native owner and its persistence guards. No binding API is available on a player
or scenario client.

The identity includes runtime, session and a distinct controller ID. Its grant
contains three independent capabilities: read scopes, operation names and exact
participant/civilization recipients. Unknown or duplicate operations, unknown API
versions and invalid/locality-mismatched recipients reject activation. Copying or
changing a returned grant cannot change the private lease. Developer player
bindings receive no scenario capability.

Calls run on the existing serialized Session lane. World-lifetime pins held by
the round scheduler do not prevent commands; executing steps and pending commands
do. Issuance is captured by active native replay recording. Owner revocation, session teardown
and world replacement invalidate clients. Seat changes do not transfer a recipient
grant to the incoming civilization; they cancel unanswered prompts to that seat.

## Owned observations

`GlobalTurn` requires the civilizations read grant. It supplies the signed turn
number for the [step subscription](content/scenario-step-checkpoint-format.md#global-turn-delivery).

`Units`, `Cities`, `Civilizations`, `Map` and `Variables` require their respective read flags.
They include hidden world information, rather than a player's visibility-filtered
projection. Each returns owned values with identity/revision and stable occupied
entity tokens where applicable. Queries do not alter knowledge, caches or RNG.

Pages use canonical slot/tile order, nonnegative offsets and limits from 1 to 32.
An expected-revision mismatch returns a stale empty page. An offset beyond the
end returns an empty page with the actual total. Map geometry is returned with
its tile page. These are bounded initial observation fields, not every internal
world field or arbitrary mutable access.

## Commands and private decisions

`Commands` lists only the lease's allowlisted operations. Submission allocates a
correlation and validates the grant before arguments. It shares the same pending
command/interaction exclusion as local player work. No player actor or affected
civilization is inferred from the displayed seat.

| Operation | Arguments | Behavior |
| --- | --- | --- |
| `scenario.change-money` | `civilization` (civilization), `amount` (signed integer) | Calls S02's existing treasury action, retaining its recipient rules, wrapping addition and clamp. Returns integer `result`; records an effect for an applied action. |
| `scenario.make-aggression` | `who`, `whom` (civilizations) | Rechecks S02's live recipient gates and invokes the owning V04 force-war service. Returns integer `result` (0/1) and Boolean `invoked`. A zero result can still clear treaties; every completed invocation records the exact request as an effect. No separate different-civilizations rule is added. |
| `scenario.give-technology` | `civilization` (civilization), `advance` (nonnegative integer) | Calls V03 with S02 source 0 and quiet false after live recipient checks. Returns integer `result` (0/1). Retains real emissary and recursive Great Library/government choices under the explicit recipient grant. The invocation effect precedes the child, so failures retain the applied prefix. |
| `scenario.dialog` | `recipient` (canonical decimal participant ID string), `spec` (PlayerDialog JSON) | Rechecks the exact recipient grant before publishing a private prompt. Uses existing authored-dialog limits, choices, optional text input and timeout/default semantics. |

The issuer polls its own `Result`; other scenario leases cannot read it. Player
clients cannot submit these operations. The recipient's frontend receives only
the private prompt and its withdrawal, without scenario effects or terminal result.
Other player bindings cannot see or answer it. Automation bindings cannot answer
an authored scenario prompt. The scenario client itself has no reply API.

The host owns the shared dialog clock and pumps `AdvanceOne`. Dialog results use
`Accepted`, `Cancelled` or `TimedOut`, with `default_used` and optional semantic
`choice`/`text`. An accepted reply or timeout withdraws the prompt immediately and
settles once. Revoking its issuer does not discard that already accepted input.
An unstarted revoked command is cancelled; an unanswered revoked prompt queues
cancellation. Cancellation after an accepted input rejects.

At most 64 command records are retained per lease. A further submission rejects
with `scenario_command_budget`; the trusted owner can use `RetireCommand` after
consuming results and draining recipient updates. Only terminal records can be
retired. No unbounded scenario update queue is added.

## Persistence boundary

The older quiescent native capsule does not encode scenario task/grant/choice history.
After activation, full continuation saves reject and native autosaves skip before
directory changes, backup removal/rotation or writes. Revocation does not clear
that historical guard. Native owners without activation retain their existing
quiescent capsule behavior. The old local checkpoint profile also rejects capture
after authority activation. Complete OC2OWN/OC2TASK/OC2DSK checkpoints and native
replay separately retain this state; see [the native replay contract](replay-format.md#native-scenario-engine-replay-oc2nrp01).

The trusted Session host now has an owned `ScenarioCommandState` component.
It captures scenario leases (including inactive owners of retained work), exact
command/interaction IDs, submission cursors, terminal results/effects and the
ordered ready queue. Restoring requires an unused candidate with the same runtime,
session and participant identities plus independent approval of the saved grants.
It does not execute commands or restart dialogs. Accepted replies, timeouts and
cancellations remain withdrawn and queued; revoked issuers stay revoked. Only
still-pending prompts are published to their recipients. A pending deadline keeps
its remaining monotonic duration at capture, rebased onto the new host clock;
time spent outside the running owner does not consume that duration. An already
expired deadline remains due, and an accepted timeout is not queued again.

This snapshot does not contain the world, RNG, round state, player delivery queues,
content or script task metadata. Its bounded [OC2CMD01 encoding](content/scenario-command-state-format.md)
validates references, lifecycle, queued inputs and dialog semantics before
returning inert data. It must be joined to the other inputs in a separately staged
complete owner for desktop save/resume. The complete owner/task codecs perform this join;
the component alone does not relax the older save guards.

An explicit classic export is a recovery operation subject to classic data
representability; it is not a resumed scenario task. See the [desktop audit](m5-acceptance.md)
for the API 1 Turn boundary, S02 dispatch and supported pending operations.

## Declared hotseat authority

`HotseatGame.StartNativeScenario` retains the host's explicit `EnableScripts`
selection without executing tasks. At authenticated human input, the host calls
`BindDeclaredScenarioScript` once per declared task. The selected package supplies
the source hash, API, read scopes and operation allowlist. Recipient grants
intersect the declaration with the retained human roster in civilization order;
N04's narrowed active-human mask does not remove other players from this grant.
Binding during setup, a pending command or temporary private access is rejected.

Private choices use the existing concealed access path. Outgoing player leases
are revoked; the scenario lease survives. Only the authenticated recipient sees
the choice, with no scenario effects or terminal results. Accepted input settles
before returning to the interrupted player's view, without changing the simulation
actor or turn. Timeout and issuer revocation withdraw unanswered choices while
access is concealed; stale access replies reject, and advancing the owner restores
the interrupted player. Revocation preserves already accepted input.

Normal turn handoffs retain the same scenario identity, recipients and task state.
`Revoke(ScenarioIdentity)` works while no player is displayed and accepts only an
identity issued by this owner. A revoked task cannot activate again. Shutdown
invalidates every scenario lease. Enabling tasks disables OC2HOT04 capture even
before the first binding, and native autosaves skip without writing or rotating
files. The explicit OC2HOT05 engine profile now retains enabled authority, activated
task identities and private scenario command state. Restoring requires exact host
approval and the displayed player’s authentication before one-time task claims.
It distinguishes that player from the interrupted turn seat and preserves accepted
input and remaining decision time. The automation launcher now supplies OC2DHT03
with explicit scenario steps and optional per-seat player tasks. Package selection
offers enabling or recovery; loading requires approval of archived scripts and the
saved player’s authentication. OC2DHT01/02 still reject this engine profile.

`S02.scenario-client-*` tests exercise this boundary through real native owners.
They are implementation evidence, not independent original-game observations or
qualification of a complete scripted scenario.

## Declared desktop activation

The [task catalog](content/scenario-scripts.md) binds source hashes and API/read/
operation/recipient requests to the selected scenario. `BindDeclaredScenarioScript`
requires an explicitly enabled native owner, issues each task only once, and
intersects recipient civilizations with its actual registered human seat.
The optional desktop Lua launcher offers activation or a labeled recovery game.
Each declared task uses a separate isolated worker; the owner advances tasks in
round-robin order when its command lane is idle. Pausing keeps host replies and
timeouts live. Hidden task output/errors are excluded from the frontend console.
Ordinary/classic saves and autosaves are disabled immediately on activation.
The optional desktop host separately persists all-step task sets at settled human
input through [OC2DSK01](content/desktop-scenario-checkpoint-format.md), restoring
their engine, private authority/decisions, task state and desktop inputs together.
Private prompt withdrawal clears the frontend's retained dialog even though it
never receives the issuer's terminal result.

The lease's `SubmissionCursor` exposes only its latest submission correlation,
including rejected attempts. Explicit [step tasks](content/scenario-step-checkpoint-format.md)
use it to reject stale metadata and competing submissions before further effects.
It neither grants a command nor reveals another lease's results.

## Declared variable operations

[Scenario values](content/scenario-variables.md) add `Variables` owned pages and
`scenario.set-integer`, `scenario.set-boolean`, `scenario.set-text` commands. Each
requires its own grant. They accept a declared `name` and a correctly typed
`value`, return `changed`, and retain committed writes across native checkpoints
and replay. Pure behavior conditions/hooks consume these values through the
existing evaluator. No client can replace the schema or acquire mutable state.


Technology commands use OC2CMD02 inside the existing native owner/task envelopes.
Queued commands recheck the live civilization; pending commands retain resolved
V03 operands, recursive Library state and the prepared private prompt. Saving
an accepted reply preserves the input without displaying or applying it twice.
Restoration does not rerun grant admission, announcements or intelligence
preparation. Cancelling a pending mechanical choice supplies its existing decline
reply and continues the grant; it does not undo the stored advance. Revoking the
issuer likewise retains accepted work; a later prompt outside its active grant
fails with earlier effects intact. Invalid negative advance identities reject at
submission. Future-technology selectors and duplicate grants keep V03 behavior.

Changing S03's Scenario flag does not revoke already issued scenario authority.
Native owner persistence retains those leases, task identities and queued replies
when both scenario flags are clear; restoration still requires the exact saved
authorizations. Initial binding keeps its existing local-scenario admission.
Capsule saving still rejects activated authority history even after mode changes.
