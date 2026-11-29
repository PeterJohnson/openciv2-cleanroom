# Declared scenario scripts

Status: initial M5 desktop package activation. This is a native extension; it does
not change classic S01/S02 files or authorize script discovery beside a game file.
Desktop step task/engine continuation is implemented below; script event
subscriptions remain open. Native owner replay is composed with desktop resource capture.

## Catalog and exact sources

A scenario entry in `openciv2-content-pack/1` may contain `scripts`, either null or
a `{path,sha256}` descriptor for an `openciv2-scenario-scripts/1` catalog. Omission
and null both declare no tasks. The entire scenario array follows the existing
nearest-overlay replacement rule; catalogs are not implicitly merged. The catalog
and every source resolve in the manifest owner's mount, using paths relative to
that mount's root, even when the catalog itself is in a subdirectory.

The catalog has exactly `format` and `tasks`. `tasks` is an ordered array of 1–32
objects with these required fields:

| Field | Meaning |
| --- | --- |
| `id` | Unique semantic task ID within this catalog. |
| `api` | Integer 1 for the implemented scenario Lua profile. |
| `source` | `{path,sha256}` for the exact source bytes. |
| `read` | Unique names from `units`, `cities`, `civilizations`, `map`, `variables`; an empty array grants no world reads. |
| `operations` | Unique names from `scenario.change-money`, `scenario.make-aggression`, `scenario.give-technology`, `scenario.dialog`, `scenario.order-unit`, `scenario.set-integer`, `scenario.set-boolean`, `scenario.set-text`; an empty array grants no commands. |
| `recipients` | Unique civilization-slot integers 1–7 that may receive this task's private dialogs. |

Two optional fields select checkpointable execution. `execution` is `coroutine`
(the default when omitted) or `steps`. Only `steps` requires `stateVersion`, an
integer from 1 through 2,147,483,647. Supplying `stateVersion` for a coroutine or
omitting it for steps rejects the catalog. A step source returns the pure function
described in [the step contract](scenario-step-checkpoint-format.md); existing
coroutine sources keep their current interpretation. Both profiles use API 1 and
the same explicit source hashes, read scopes, operations and private recipients.

Source files contain strict UTF-8 without a BOM, at most 65,536 bytes. The resolver
validates hashes and archives the exact catalog/source bytes. Unknown fields,
API versions or grant names, duplicate task IDs or grants, invalid paths, bad
UTF-8 and exceeded limits reject before a candidate replaces the current game.
Loading a catalog does not compile or execute Lua or grant any capability.

For example:

```json
{
  "format": "openciv2-scenario-scripts/1",
  "tasks": [{
    "id": "task.branch",
    "api": 1,
    "source": {"path": "tasks/branch.lua", "sha256": "<SHA-256 of source bytes>"},
    "read": ["units", "civilizations"],
    "operations": ["scenario.change-money", "scenario.dialog"],
    "recipients": [1, 2, 3, 4, 5, 6, 7]
  }]
}
```

The example hash is a placeholder, not an admissible descriptor.

## Explicit activation

Desktop package setup offers **Enable declared scripts**, **Start without scripts
(recovery)** and cancellation. Enabling requires the Lua desktop host. A host
without that capability offers only recovery or cancellation. Default selection
is recovery; selecting a package or importing a classic file never starts code.

`NativeScenarioSelection.EnableScripts` records the trusted host's explicit choice
for the fresh owner. After S01 chooses the human civilization, the desktop binds
each declared task through `BindDeclaredScenarioScript`. Grants come from the
archived declaration. This initial single-player owner intersects recipient slots
with its actual registered human seat; an AI or nonexistent slot does not create
or impersonate a participant. Scripts query their effective recipient identities.
Player leases and copied declaration values cannot change those private grants.

Each declared task activates at most once per owner, including after cancellation
or failure. Restart requires a fresh scenario; the UI cannot rerun an effectful
prefix by pressing Start again. The Lua task independently verifies the exact
UTF-8 source hash and API version before creating its interpreter.

Multiple tasks receive leases in declaration order and take turns at settled
command boundaries. An explicit step finishes before another step interpreter
starts, so a task waiting on a private choice cannot strand another interpreter
mid-evaluation. The scheduling cursor is retained in task checkpoints. Pending gameplay or private decisions retain the shared
Session mutation lane. Each task has its own bounded interpreter worker and
command/output budgets. Pause/cancel controls apply to this task set; accepted
replies remain owned by Session and settle once. Only a prompt visible to the
current frontend is followed. Script logs and raw errors can contain hidden world
data and are not copied into that player's console or status detail.

## Current persistence boundary

Enabling scripts disables ordinary/classic continuation saves and suppresses
autosaves before directory/backup/write operations. Finishing or cancelling tasks
does not clear that guard. The optional desktop automation host instead saves
all-step catalogs with the [OC2DSK01 desktop image](desktop-scenario-checkpoint-format.md)
at a settled human-input/step boundary. It includes the OC2TASK1 engine/task image,
pending or accepted private choices, and retained desktop inputs. Save and New /
load remain accessible during an admitted private choice. Loading explicitly
approves the saved tasks and stages engine, task and view state before replacing
the installed game; no accepted prefix is rerun.

Coroutine task sets still reject checkpoint capture, even when finished. Automatic
scripted saves and unsupported nested event stacks remain open. Engine replay now
records operations and private decisions from an owned checkpoint without running
producer Lua; see [the replay profile](../replay-format.md). The optional desktop recorder joins captured text/media/storage and native owner
inputs through OC2DNR01; its replay output is a world comparison image, not a task checkpoint. A capsule
written without enabling scripts reloads without execution. Explicit classic
export remains a recovery operation, not a complete task continuation.

The activation choice describes the selected catalog's persistence support. Full
M5 still requires the remaining scenario event and task-persistence joins, complete
native content, hotseat and editor integration.

The variable read/write operations use [declared native scenario values](scenario-variables.md).
Their schemas belong to the selected gameplay behavior resource; tasks cannot add
or change declarations. Read and write grants remain independent.

## Native unit orders

`scenario.order-unit unit=SLOT:TOKEN civilization=OWNER x=X y=Y` is an independently
granted API 1 operation. The script obtains an owned target through its separately
granted `units` page. Admission and execution both require that exact live token
and expected owner, and a destination within the map and signed 16-bit coordinates.
Deleted/reused targets fail with `stale_unit`; changed ownership fails with
`unit_owner_changed`; malformed destinations fail with `invalid_destination`.
A request does not grant observations, player authority or dialog recipients.

The operation uses S02 §9 MoveUnit's per-unit eligibility and assignment: the
owner must be alive and outside the active human set, the unit must have an
in-bounds position, signed attack at most 98, and an eligible current order
(neither AIIdle nor Sleep, signed order at most 3). An ineligible live unit
completes with `result=0` and no effect. Otherwise it assigns GoTo, AI task 55 and
the destination, completes with `result=1`, and publishes one effect bearing the
command's arguments. Movement and its costs remain with the ordinary U04/AI turn
callers. No immediate relocation, path search, random draw or action-point cost
occurs. This native command selects one tokenized unit; classic event rectangle,
slot-selector and quantity semantics remain unchanged.

Queued orders and terminal results use the existing command-state encoding in
full native owner checkpoints. Restore revalidates the target when executing a
queued order; it does not reissue a completed order. Cancellation or lease
revocation before execution leaves the unit unchanged. Failure of the producing
Lua task after completion retains the order. Replay executes the recorded command
once without running the producer Lua source.
