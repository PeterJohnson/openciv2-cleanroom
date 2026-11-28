# Declared scenario scripts

Status: initial M5 desktop package activation. This is a native extension; it does
not change classic S01/S02 files or authorize script discovery beside a game file.
Explicit step task/engine continuation is implemented below; desktop save/install,
script event subscriptions and replay remain open.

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
| `read` | Unique names from `units`, `cities`, `civilizations`, `map`; an empty array grants no world reads. |
| `operations` | Unique names from `scenario.change-money`, `scenario.dialog`; an empty array grants no commands. |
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

Enabling scripts immediately disables full continuation saves and suppresses
autosaves before directory/backup/write operations, even before the first task
is bound. Finishing or cancelling tasks does not clear that guard. Current native
capsules used by the desktop save button do not yet install a complete enabled
scenario continuation. The trusted desktop adapter now captures/restores an
[OC2TASK1 engine/task image](declared-scenario-checkpoint-format.md) for all-step
catalogs, including pending and accepted private choices. Coroutine task sets
still reject checkpoint capture, even when they have finished. Desktop loading,
presentation restoration and atomic installation of this new image remain open. A capsule written without enabling scripts
therefore reloads without execution. Explicit classic export remains a recovery
operation, not a complete task continuation.

The desktop activation choice states this save limitation. Completing M5 still
requires versioned task data, pending-command reconciliation, private-choice
save/load, scenario replay, hotseat and editor integration.
