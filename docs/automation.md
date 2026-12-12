# Lua automation

The optional runtime is [Lua-CSharp](https://github.com/nuskey8/Lua-CSharp)
(`LuaCSharp` **0.5.8**), pinned in `Directory.Packages.props` and NuGet lock files.
It runs as managed code on native .NET and WebAssembly; no Lua C library, P/Invoke
wrapper or native build preparation is required. The optional desktop launcher
uses a private framed pipe between the task owner and its interpreter process.
Historical stock Lua 5.5.1 / ABI 1 receipts in [validation](validation/README.md)
apply only to their recorded revisions, not to this runtime migration.

`OpenCiv2.Automation` depends on the portable descriptor parser and Contracts.
It never references Core, Query, Session, Avalonia or native I/O. A trusted owner
constructs a `ScriptTask` with an exclusive `ControllerKind.Automation` player
binding or an explicitly issued `IScenarioClient`, then calls `Tick()` on the session mutation lane. Each tick starts or polls one
Lua resume and processes at most one yielded request. The owner advances session operations
separately, reads task `Results`/`SubmittedCommands`, drains relevant presentation
updates, and retires commands only after their consumers finish. `Results` uses
the task's active client lease; revocation still prevents queries. Tasks do not own worlds.
The optional native/browser test hosts supply the production session as their
composition root.
The normal headless solution, CLI, console and Avalonia host do not require Lua.
The [optional desktop launcher](BUILDING.md#optional-sqlite-and-lua) loads one
explicitly selected script for Alder Valley or a full generated/loaded single-player game.
Use `--game new` for the setup/load screen or `--game generated` with the ordinary
classic-content and generation options; the default remains Alder Valley.

## API 1

The prelude exposes these explicit operations; dispatch never uses reflection:

- `game.units()` returns only own-unit observations: numeric slot/x/y/type and an
  exact decimal-string lifetime token. No mutable engine object crosses the API.
- `game.production_events()` drains the binding's own-city completion queue. The
  result contains `events` and a `dropped` count. Each event contains `city` with
  slot and token, signed production `item`, and decimal strings for the revision
  and originating command ID (`cause`).
- `game.production_choices(city)` returns `ready` and current `options` for a
  matching owned city token, with a decimal-string `revision`. Each option has an item `id` and `name`.
  Full sessions use pure C06 eligibility; querying does not calculate city economy,
  run AI advice or save a production-opening snapshot. The normal command revalidates
  the choice and may ask for the category-switch stock penalty confirmation.
  The example keeps waiting while the player answers that retained dialog. The query
  returns nil for unavailable cities and games without this observation.
- `game.commands()` returns descriptor help strings.
- `game.command(text)` uses the ordinary bounded console grammar and typed
  descriptor validation; it returns admission status, not synchronous completion.
- `game.result(commandId)` returns current status, code, effect count, typed result
  fields and any interaction (ID, prompt, allowed choices). Optional `text_input`
  metadata supplies `label`, `initial`, `max_length` (Unicode scalar characters)
  and `submit_choice`.
- `game.reply(interactionId, choice, text)` accepts an optional string for the
  designated text choice, including an empty string. Omit it for ordinary choices.
  Invalid or oversized text leaves the interaction available. Replies and
  `game.cancel(commandId)` use ordinary
  session receipts. A task can operate only on commands it submitted, even when
  another controller belongs to the same participant.
- `game.wait()` yields until the next owner tick; `game.log(text)` appends bounded
  output. IDs/tokens are canonical decimal strings; signed command integers stay
  exact signed 32-bit values.

The representative operation is the production confirmed `unit.stack-bottom`
command from the [application seam](application.md). A script can submit,
poll for its asynchronous interaction, reply, and poll for completion. Admission,
foreign-target rejection, stale-target revalidation and actual U01 stack mutation
remain in the session. Direct API, console and Lua tests compare the resulting
full stack links, effect count and unchanged gameplay/presentation RNG. Existing
Avalonia input checks exercise the same command separately.

The [next production example](../examples/automation/next-production.lua)
waits for one city to finish a build, selects a different item from its current
choices, and waits for the result. Its test submits the same request by hand and
replays the recorded Lua request on a matching initial save and turn sequence.
All three games produce identical saved state. The task exposes the parsed
requests and admission receipts in `CommandAttempts`, including rejected
requests. The desktop recorder also captures replies and cancellations at the
session boundary.

### Player task handoff boundary

The trusted host may call `SuspendForHandoff` only after the session has revoked
the outgoing player's binding. While `SuspendedForHandoff` is true, ticks do not
resume or poll the interpreter and no yielded request reaches the game. The VM,
private output and accepted command IDs stay with that player's task; they must
not be displayed in an incoming player's panel. Revocation detaches the binding's
delivery queues. Queries through the suspended task still fail through its revoked
lease. This is in-process suspension, not a durable VM checkpoint.

After authenticating the same player, the host calls `RebindAfterHandoff` with a
fresh automation lease matching the original runtime, session, participant,
observer and access class. A different seat, replaced session or changed grant
is rejected without resuming the task. Explicit user pause survives rebinding;
completed or cancelled tasks cannot be revived. Retained command results are
polled through the new lease without resubmitting earlier commands. The host
must retain their records until the task releases them. Cached entity targets
still undergo the ordinary live token/ownership checks when used after return.
Scenario tasks use their separate session authority and cannot use this player
handoff API. The optional desktop launcher owns a separate task and isolated
worker for each hotseat participant. Each player explicitly starts the selected
script on their own turn; a returning player resumes only after authentication
and admission to their input phase. A handoff removes script controls and output
along with the console and other private views. Replacing the game disposes all
old workers and opens the selected script in the Ready state without executing it.
Tasks for retired or eliminated participants stop and release their workers.
Eligibility uses N04's retained roster and living civilizations, not its temporary
active-human mask, so another player's turn cannot cancel a merely suspended task.

Classic HOT saves and autosaves contain game state only; their loading does not
resume scripts. Coroutine tasks still block full native saving while live, including concealed
tasks. Explicit player steps use OC2DHT02 to save all seats, archived source,
engine state, resources and supported private dialogs. The automation launcher's
`--human` mode can load these files without the original source path, after
script approval and saved-player authentication. Ready/terminal tasks do not
start implicitly and paused tasks stay paused. For the separate joint-task replay profile see the
[hotseat evidence](m5-desktop.md#joint-player-and-scenario-operation-replay).

## Bounded player observations

API 1 also exposes the following additive query methods. All use the bound
player's existing `IPlayerClient`; no query accepts another observer or grants
scenario authority. They read immutable observations and never issue commands,
calculate a city, run advice, or advance RNG. The existing `game.units()` remains
available, but a large result can exceed its reply budget; use `units_page` for
full-game lists. The [inspection example](../examples/automation/inspect-player.lua)
reads these views and explicitly prepares city/advisor reports.

| Call | Data |
| --- | --- |
| `game.units_page(offset, limit, revision)` | Owned unit `target`, `position`, `type`, raw `moves_used`, `damage`, `orders`, and optional `home_slot`. Full-session `status` contains name, domain, movement allowance/remaining, hit points/maximum and veteran status; otherwise `status` is nil. |
| `game.cities_page(offset, limit, revision)` | Owned city target, position, name, size, signed production item, food stock and shield stock. |
| `game.status()` | Full-session turn/year, phase/input/command flags, command availability hints, completed rounds, civilization/ruler/title, treasury, government, rates, research summary and active-unit target. Returns nil without a full-session provider. |
| `game.advances_page(offset, limit, revision)` | The full-session observer's discovered advance IDs and names. |
| `game.map_page(layer, offset, limit, revision)` | `tiles`, `units` or `cities` from the existing filtered map provider. No map returns nil. |
| `game.notices(after, limit)` | Non-consuming private notice history after an exact decimal sequence string (default `'0'`). |
| `game.city_report(city, section, offset, limit, revision)` | Explicitly prepared owned-city information. The default section is `summary`. |
| `game.advisor_report(kind, section, offset, limit, revision)` | An explicitly prepared advisor report for this player. Kind is the same integer 0–8 as `advisor.prepare`; the default section is `rows`. |

Offsets are zero based, nonnegative signed 32-bit integers; limits are **1–32**,
default 32. Omitted offsets default to zero. An offset past the end returns an
empty page, without wrapping. Pages contain `observation`, `stale=false`,
`offset`, `total`, `next` (nil at the end), and `items`. Metadata carries decimal
strings `runtime`, `session`, `revision`, numeric `observer`, and `provenance`.
Map pages say `ObserverFiltered`; owned observations and private prepared reports
retain the provider's provenance. Maps additionally carry `map.width`,
`map.height` and `map.flat`. Map rows retain the provider's order; tile indices
use W01 row order, with doubled coordinates
`x = 2 * column + (row % 2)`. Positions always have numeric `x` and `y`.

To scan consistently, pass the first page's exact revision string to subsequent
calls. A different current revision returns only `stale=true` and the new
observation stamp, with no rows or count. Restart at offset zero. Queries do not
pin a world across yields. Runtime/session identity remains bound to the task's
revocable client. Targets contain numeric `slot` and an exact decimal-string
`token`; IDs, notice sequences/omitted counts, and `status.completed_rounds`
also retain exact string representation rather than Lua number rounding.

Map tile data includes terrain (nil for unexplored tiles), remembered
improvements, river/resource/grassland-shield data, and facts for huts, ownership
and airbase occupants. Map facts have `state` (`Known`, `Withheld`, `Unavailable`)
and `value`; a known nullable value can still be nil. This preserves known absence
versus withheld/unavailable data. Map units expose only admitted type/owner,
position, an optional own target, and the provider's health/order/waiting/veteran/
automation/work/stationary-aircraft facts. Detected foreign units have no own
command target or private details. City rows expose admitted names, sizes and
optional details; only `Own` map knowledge supplies a command target. The binding
adds no live foreign city lookup to the map provider.

Notice replies contain `observation`, cumulative `omitted`, `oldest` (nil for an
empty history), `next`, and `items` of sequence/turn/text. Pass `next` as `after`
to continue; other clients' reads do not consume these notices. With no newer
item, `next` preserves the input cursor. The current Session history retains 64
items; `oldest` and `omitted` make dropped older history explicit. Notice sequence
is the cursor because new notices need not change the gameplay revision.

City report sections are `summary`, `tiles`, `specialists`, `facilities`, `units`,
`supported`, `routes`, `supplies`, and `demands`. Summary is a fixed object with
observation, city target, name/owner/position/size, food stock, disorder/celebration/
improvement-sale flags, rates, citizen counts, resource totals, and production
item/name/stock/cost/turns/automation flags. It does not use the offset. Other
sections use the page shape, plus `city` and `section`. Nullable tile yields,
foreign unit details, and route partner targets remain nullable. Route commodities,
supplies and demands have commodity IDs and available names. Row fields mirror the semantic
`CityManagementReport` contracts using snake_case, without format/private storage
fields.

Advisor pages add `kind`, `section` and `heading` (actor, civilization, ruler/title,
government, year). Their `rows` contain city-status, city-attitude, top-city,
military, military-loss, trade-city, science-advance, wonder or demographic rows
respectively. Trade also has a separately paged `buildings` section and `totals`
(tax/science/upkeep/research turns); science adds its current `research` summary.
Unknown yields, research, wonder locations/names and demographic leaders stay nil.
The row values come solely from the already admitted `AdvisorReport` contract;
formatting or reading a page does not rerun its preparation.

A valid but unprepared, invalidated, stale-target or foreign city report returns
nil. Advisor reads return nil until preparation and after a published change.
Use ordinary `city.prepare` or `advisor.prepare` commands and wait for completion
before reading. If a current report exists but its revision differs from the
requested one, the result is `stale=true`. Invalid page/layer/section/kind syntax
fails explicitly; it is not a hidden-state lookup.

The **64 KiB host reply budget** and per-container entry bounds still apply,
including appended metadata keys. A single oversized name or a deeply populated
row can fail with `host_reply_budget`; pagination does not silently truncate values.
Each call reads the provider's bounded game snapshot (the map admits at most
32767 tiles), then serializes at most 32 selected rows. No mutable world or provider
reference crosses into Lua, and no cross-call snapshot cache retains a replaced game.

## Authored player dialogs

`ui.message(spec)` waits for acknowledgement; `ui.choose(spec)` waits for an
ordered labelled option. Both return `{outcome, default_used, choice?, text?}`.
`outcome` is `Accepted`, `Cancelled`, or `TimedOut`. A message's accepted `choice`
is `ack`; a choice returns the author's stable string ID, independent of its label.
Cancellation has no choice/text. Timeout returns the declared default, if any,
with `default_used=true`; a text default uses the declared initial text. Without a
default, timeout has no choice or text. Missing human input never invents a choice.

```lua
local result = ui.choose{
    prompt='Choose a plan',
    options={{id='expand',label='Expand',detail='Prepare another settlement'},
             {id='improve',label='Improve'}},
    text={label='Plan name',initial='Next turn',max_length=40,submit='improve'},
    timeout_ms=60000, default='improve'
}
if result.outcome == 'Accepted' then game.log(result.choice) end
```

`prompt` is required. `options` is required only for choices; messages supply one
`OK` acknowledgement and reject options/text. `detail` and text `initial` default
to empty strings. `text`, `timeout_ms`, and `default` are optional. Text is required
only when replying with its `submit` option; other options cannot carry text.
No recipient field is accepted: the recipient is the creating player's participant.
Unknown fields, duplicate IDs, invalid defaults, and malformed payloads fail
explicitly. All authored prompts are cancellable.

Limits: 1–16 options; IDs are 1–64 ASCII letters/digits or `_.-`; prompt up to
4,096 Unicode scalars; labels 256; details 1,024; text label 128; initial/reply text
up to its declared 1–256 scalar limit. Required prompt/labels cannot be blank.
NUL is rejected. The encoded version-1 JSON content has a 32 KiB UTF-8 limit,
inside the existing 64 KiB host request budget. Timeouts are integer milliseconds,
1–3,600,000, measured by Session's host-owned monotonic clock from presentation.
A default must name an option and requires a timeout. Human wait time consumes
neither Lua resumes nor worker exchange deadlines. Pausing a task leaves its
interaction and deadline serviced; the reply is consumed when the task resumes.

Session admits `ui.dialog` only for automation bindings in hosts that explicitly
register it (Alder Valley and full single-player play). A pending local command or
dialog rejects another submission. It does not create nested decisions inside a
pending gameplay operation. Session validates both admission and execution;
frontend/headless recipient controllers answer via the normal interaction API.
Automation controllers cannot answer authored dialogs, including through a forged
`game.reply` or a direct `ui.dialog` command. A task may still answer its ordinary
gameplay-command questions under the existing rules.

Every prompt consumes one command from the task budget. The task retains its
command/result and waits on the host side. Invalid requests or rejected admission
fail the task with an explicit diagnostic. Stop/error requests ordinary cleanup;
revoking its creating lease cancels an unanswered authored prompt. An already
accepted reply/timeout settles once, even if the task is subsequently stopped.
Replaced sessions invalidate the old command and interaction lifetimes. Dialogs
carry no engine targets; later gameplay commands revalidate their own retained
unit/city targets normally.

The [choose-plan example](../examples/automation/choose-plan.lua) demonstrates a
message, labelled choice, text field, and timeout default. The shared headless
suite and desktop input driver execute this same script. Authored-game replay
records normal submitted content/replies and explicit timeout decisions; format 3
adds timeout entries while preserving format 1/2 decoding. Replay uses a fixed
clock and recorded decisions, without human input or rerunning Lua. For full-session replay, saved steps and hotseat see
the [desktop profiles](m5-acceptance.md). The scenario profile below adds explicit private recipients.

## Scenario profile, API 1

A trusted host constructs `ScriptTask(IScenarioClient, source, limits, factory)`
with an exclusive scenario lease. It validates API 1 and the SHA-256 of the exact
UTF-8 source against the issued identity before creating an interpreter. No player
binding is manufactured. The same task loop, transport, dialog waiter, typed
results, command accounting and cleanup serve both profiles. A custom machine
factory must select `ScriptProfile.Scenario`; the desktop isolated worker carries
that explicit profile in its private start frame. A missing profile remains
Player for existing protocol-1 clients; unknown profiles reject before source runs.

The scenario prelude provides `scenario` instead of `game`. Host dispatch enforces
the lease independently of Lua tables and rejects forged cross-profile requests.
There is no scenario reply, arbitrary field-write, player impersonation or grant API.

- `scenario.identity()` returns `identity` (runtime, session, controller, scenario
  ID, script hash and API version), numeric `read` flags, permitted `operations`,
  and `recipients` containing exact decimal-string participant IDs and civilizations.
- `scenario.units_page`, `cities_page` and `civilizations_page` take optional
  offset/limit/revision arguments with the same 0/32/exact-decimal defaults as
  player pages. They return identity, revision, stale/offset/total/next and owned
  items under the corresponding read grant. Units/cities include owner IDs and
  stable targets. Civilizations include alive/human, treasury, government,
  research and advances. These reads include hidden state and consume no RNG.
- `scenario.map_page` takes the same page arguments and returns width/height/flat
  plus `tiles`, whose page contains position, terrain, river and feature flags.
- `scenario.commands`, `command`, `result`, `cancel`, `wait` and `log` have the
  common task semantics under scenario grants. The allowlist covers treasury,
  aggression, technology grants, unit creation, unit orders, typed variable
  changes and private dialogs. Each task sees only its granted operations. Polling cannot access
  another task's command IDs, even on the same scenario lease.
- `ui.message(participantId, spec)` and `ui.choose(participantId, spec)` require an
  explicit decimal-string recipient from the grant. Their specs and typed results
  match player dialogs. The recipient frontend alone replies; scenario Lua waits
  without consuming VM tick budget. Accepted replies survive task cancellation,
  while later script effects do not execute. Pause does not stop host timeouts.

The shared native/browser tests run real Lua against a packaged native scenario
owner: hidden reads, a treasury effect, private choice and post-choice effect;
forged host operations, source mismatch, denied scopes, timeout/pause/revocation,
retained accepted effects and failure after effects. Both profiles use bounded
requests/replies, output, instructions and calls; isolated desktop tests exercise
both profiles' heap caps. The optional desktop launcher also supports explicitly enabled
[declared package tasks](content/scenario-scripts.md), explicit-step checkpoints
and native owner replay with captured resources. Local hotseat step tasks retain authenticated player and scenario state.
Coroutine stacks cannot be saved. Legacy native continuation saves remain guarded after scenario
authority activation; step tasks use the separate desktop checkpoint format. See [scenario authority](scenario-client.md).

## Limits and lifetime

Default limits are 100,000 instructions per resume, 200 resumes, 64 command
attempts, 4 KiB output and 64 KiB user source. Hard maxima are one million
instructions, 10,000 resumes, 128 command attempts and 64 KiB output.
Instruction counts round down to 1,000-instruction hook quanta; the hook counter
resets each tick. Prelude instructions count toward the budget. Exhaustion uses
Lua-CSharp cancellation, which propagates through `pcall` and stops the task.

Lua values use the .NET garbage collector. The default in-process machine has
**no per-task memory cap**. The desktop launcher instead runs each task in its
own interpreter process with a **128 MiB managed heap limit**, including the
interpreter and reply data. It verifies that limit before executing Lua. This
is not a total process/RSS limit or an OS security sandbox. Instruction limits
do not bound time or allocation inside a library function. String repetition remains capped at 65,536 repetitions
(including empty strings) to bound library loop work.

Host request and reply payloads are capped at 64 KiB. Replies contain owned
JSON nodes converted to Lua values (nil, boolean, exact signed i32, UTF-8 text, arrays and
string-keyed objects), with at most 4,096 entries per container. The fixed API
shapes bound nesting. Reply accounting charges one byte per scalar tag, four bytes
per integer/string length/container count, and UTF-8 text bytes, retaining the
previous API's payload budget independently of the interpreter transport. Oversize query responses
fail explicitly; the bounded page APIs above avoid unbounded list replies.

The managed host binding yields its Lua-CSharp coroutine before session dispatch.
The default machine resumes inline with the pending reply on the next owner
tick. The desktop machine exchanges bounded frames asynchronously over private
redirected pipes; it receives only the script and observer-filtered replies,
never a session or client reference. Game dispatch remains on the owner lane.
A five-second deadline per exchange terminates a stalled worker without blocking
the UI. An allocation failure ends the task with `memory_budget`; timeout and
unexpected process exits have distinct diagnostics. Disposal cancels an inline
suspended yield or terminates the desktop worker. Completion, cancellation and
failure stop further requests while preserving completed game effects. Pausing
stops polling/dispatch; a resume already executing may finish in the worker.

Lua-CSharp implements the Lua 5.2 language/library surface, rather than the old
Lua 5.5 runtime. Byte-string mode preserves UTF-8 byte lengths and slicing;
strings crossing the host boundary are strictly validated. Malformed host text
fails with `invalid_utf8` on both runtimes. IDs/tokens remain decimal strings to
avoid loss of precision in Lua-CSharp's double-based numbers; signed i32 command
values remain exact. The previous stock `utf8` library is unavailable.

The interpreter opens restricted base/table/string/math libraries. File, process,
package, debug, network and child-coroutine capabilities are absent. Loaders,
metatable mutation/access, user finalizers, random streams, pattern search,
table sorting/moving and `xpcall` are unavailable. Lua diagnostics name the
combined `automation` chunk; line numbers currently include the prelude.

An owner can pause a task between ticks and resume it with the same Lua stack
and remaining tick budget. The owner keeps advancing the session while the
task is paused. Cancellation works from both running and paused states.
Cancellation/error/completion stops further submissions and requests ordinary
cancellation of unfinished task commands. The owner must continue pumping accepted
cancellations and required replies. Completed effects are never rolled back;
`Results` reports those effects through the original lease before retirement.
Revocation prevents the task from issuing further cancellation/replies; the
session owner retains responsibility for outstanding interactions. Dispose tasks
before disposing the session, and do not concurrently call task methods.

Script loading is explicit. The optional desktop launcher accepts a UTF-8
script up to 64 KiB. Its sidebar starts, pauses, resumes and cancels that
script. Each start uses a fresh automation binding on the human seat. The
session keeps advancing during a pause, and visible script interactions use
the same dialog and replies as player commands. A successful reload stops the
old task. Start the script again to attach it to the loaded game. In the full
single-player host, setup suspends ticking the old game and task; cancelling setup
returns to that task. Failed/cancelled load candidates retain it. Successful
replacement disposes the old task before its game, then presents fresh script controls.
Pause/cancel controls remain accessible while a command interaction is visible.

Use `--script PATH --record TRACE` in the optional launcher to write a local
replay journal on close. The journal starts with the fresh Alder Valley
profile and contains ordered player and automation inputs, receipts,
continuation steps, imported save bytes, and hashes of explicit saves. It
includes the selected script's SHA-256. The trace is versioned separately
from classic saves.

`--replay TRACE --output SAVE` runs headlessly, verifies receipts and recorded
save hashes, and writes a new classic save if the journal ends with no pending
command. Replay needs the journal and the matching game profile. It never
loads the script. Journal export stops at its size or step limit and reports
the error without interrupting the game. Both outputs require a new path.

For generated presets, add `--record TRACE` before `--game generated` and the
normal content/setup options. The launcher captures selected classic text,
preset values, seeds, initial preferences/Hall/save files and the full owner journal
in a [desktop replay capsule](replay-format.md#desktop-generated-capsule).
Recording uses frozen input reads and normal native output writes. Replay checks
this build/runtime identity, reconstructs private content, and keeps storage in
memory; it does not open the original installation or storage directory. It does
not execute Lua. A successful replay exports a new classic save.

Use `--game loaded --classic-content HOME --load-save SAVE [--seed N]` to start
from an ordinary single-player save. Add `--record TRACE` immediately after the
script path to capture the save, home/save-relative text, initial storage and
actual F06 completion inputs. The loaded profile rejects scenario status/events
and `.SCN` alternative selection until those additional dependencies are captured.
The ordinary loader remains available for them without recording.

For graphical random/custom/premade setup, launch with
`--script PATH --record TRACE --game new`. Exact setup replies and any premade
pattern clock value are captured; failed or cancelled attempts may retry. Replay
runs the same F05 setup using the transcript and selected raw map bytes. Ordinary
loads selected from that screen use the loaded profile above.

Each profile records one successful owner. New/load replacement controls are
unavailable after installation while recording; the [native scenario and hotseat profiles](m5-acceptance.md) have separate recording paths. Close only after gameplay commands and dialogs settle;
closing with pending work reports an export failure. Storage failures, unsupported
paths or resource limits also invalidate export while ordinary game effects remain.
No truncated successful recording is produced. Capsules include selected local data
and existing `.SAV` files needed for backup rotation; they are not classic saves
or portable task checkpoints.

`PlayerStepTask` provides the [explicit player-step state and metadata contract](content/player-step-checkpoint-format.md).
Fresh bounded steps propose one command and preserve its retained result across
metadata restore; script hashes, state/API versions and exclusive submission
cursors prevent accidental restart of earlier work. Player observations use the
existing scoped read adapters. This does not persist a Lua stack. The [desktop audit](m5-acceptance.md) records owner saves, authenticated
hotseat step files and player subscription isolation. Browser resource isolation and
Windows/macOS qualification of the desktop worker are deferred.

## Build and evidence

See [managed commands](BUILDING.md). The optional solution and browser host
restore the same pinned NuGet runtime. Published dependency inventories include
the Lua-CSharp runtime, annotations and source generator, with their pinned MIT
license attribution under `packaging/notices/`. Ordinary console/core builds
remain independent of these packages.

`OpenCiv2.AutomationCases` contains 22 portable groups shared by native and browser
hosts: command equivalence, observer filtering/descriptors, instruction limits,
managed runtime/UTF-8 and suspension behavior, host/output/command bounds, script
errors, cancellation before and after effects, GC/disposal, revoked authority,
task command ownership, stale targets, restricted capabilities/limit admission,
error after effects, the city production policy with replay and pause/resume, text
replies, and three
observation groups covering actual Session filtering, page bounds, and admitted
report/notice serialization. The report vectors do not replace provider privacy
tests; the desktop inspection script also exercises all nine real advisor providers.
Both runners use the production session and Lua-CSharp.
The runtime group also exercises allocations beyond the retired 2 MiB cap,
delayed resumes, pause and authority revocation before dispatch. The Linux native
play driver additionally exhausts a real worker heap after a committed turn and
stalls a worker during a visible interaction, then continues playing.

`run_automation.py` records 12 assembly manifests, exact compiled inputs and
locked dependency graphs, runner inputs and invoked artifacts before/after
execution. Report format `openciv2-production-lua/2` distinguishes this runtime
from the retired native bridge. `compare_automation.py` validates identities and
compares all 22 results and actual production stack links, effect count, changed
flag and output. Evidence tests reject missing/duplicate cases, failures, changed
outcomes, stale assemblies/locks and old bridge reports. Browser runs have a
process watchdog and reject page errors. Full automation UI and subscriptions
remain M4; cross-platform claims require new receipts for this runtime.

## Explicit scenario steps

`ScenarioStepTask` provides the [explicit-step and checkpoint contract](content/scenario-step-checkpoint-format.md).
A fresh interpreter proposes one next phase/data and optional command, with only
granted reads during evaluation. Pending IDs reconcile against the same private
lease rather than resubmitting an accepted effect. Shared tests transfer a task
before and after reply acceptance, preserve earlier effects and resume its branch
once. The task component is composed with native world/Session restoration and
declared package selection below. Supported turn-entry event checkpoints and native desktop replay are composed
with that owner. Other nested event stacks and task checkpoint profiles remain open.


Declared native scenario catalogs may select `execution: "steps"` and a positive
`stateVersion`. The desktop's `DeclaredScenarioTasks` composes those tasks through
Contracts, retaining its scheduler and completed task histories. Its OC2TASK1
image binds every step checkpoint to a complete OC2OWN01 engine image. Restoration
checks the archived declaration, authority and accepted commands before any new
interpreter is created. Existing coroutine catalogs retain their behavior and
cannot checkpoint. The optional desktop host saves all-step sets with retained
view inputs, independent resume approval and atomic candidate/file replacement;
see the [desktop image contract](content/desktop-scenario-checkpoint-format.md).
Scripted autosaves remain suppressed.

The scenario profiles also expose `scenario.variables_page(offset, limit, revision)`
under the `variables` read grant, returning owned `{id,value}` rows. Declared
integer/Boolean/text values change only through their explicitly granted set
commands; [the variable contract](content/scenario-variables.md) defines persistence
and pure rule access. The player profile does not expose this page or its writes.


Explicit player steps also follow hotseat seat authority. Handoff discards an
uncommitted pure interpreter and resumes the last committed phase under fresh,
authenticated access; accepted commands are reconciled once. Pause and cumulative
budgets survive. The optional desktop launcher selects this path with `--steps`.
Classic HOT files still omit tasks. Native OC2DHT02 files retain explicit
per-seat tasks, including paused and concealed seats; coroutine stacks remain
excluded. See the [step handoff contract](content/player-step-checkpoint-format.md#hotseat-rebinding-and-oc2pst02).

Declared scenario tasks now have a hotseat engine owner path. Their identity and
grants belong to the session, so private access and normal turn handoffs retain
the same client. Coroutine tasks may remain paused across a handoff; explicit
step tasks may detach/rebind their task checkpoint against that retained client.
Recipients come from `scenario.identity().recipients`, not civilization-number
aliases. The shared `hotseat-scenario-tasks` case uses both task forms to commit a
treasury effect, wait for a different player's authenticated choice, remain paused
through a normal handoff, then execute the later effect once. This is live engine
and interpreter coverage. The desktop integration below adds declared-task
scheduling and complete step files. Replay records operations independently
of producer execution.


Hotseat scenario step tasks also have engine-component continuation tests through
OC2HOT05. Pending or accepted private foreign-player input, retained commands and
paused/completed step metadata restore under the same approved scenario identity,
after saved-player authentication. The interrupted normal turn survives the
recipient view and later effects execute once. The desktop automation launcher
now joins these components in OC2DHT03, including
optional per-seat player tasks. Its scheduler preserves one active step evaluation,
conceals player controls at handoff and retains session-owned scenario tasks.
Scenario sources remain explicitly enabled and approved; loading restores archived
metadata after the saved player authenticates. For an authorized native hotseat save,
the [desktop replay capsule](m5-desktop.md#desktop-native-hotseat-replay-capsule)
records accepted operations and choices, including explicitly approved initial
player leases and timed hotseat sessions. It does not restart a Lua interpreter.
Keep the native task save for continued automation. This replay qualification
does not cover all startup profiles or add task state to classic files.
