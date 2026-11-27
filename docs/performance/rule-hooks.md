# Numeric rule-hook resource policy

M4a desktop supports **in-process numeric profile 2**, selected explicitly by the
optional Lua provider. It executes synchronously at the existing simulation
boundary. Only compiled prototypes are reused; each invocation creates fresh
module, environment, upvalue, input and library state. Data-only games use the
typed C# evaluator and require no Lua dependency.

The profile name remains `openciv2-numeric-lua-pilot/2` for content identity.
Qualification does not silently rename it or change its admitted behavior.
Lua-CSharp remains pinned to 0.5.8. API, profile, runtime, source and binding
identity remain part of custom continuation/replay admission.

## Deterministic execution limits

| Resource | Limit |
| --- | ---: |
| UTF-8 source bytes per module | 4,096 |
| Source tokens / syntax nesting | 256 / 16 |
| Declared owned input fields | 16 |
| Stack slots / bytecode instructions per compiled function | 64 / 1,024 |
| Literal array capacity / literal hash capacity | 64 / 64 |
| Executed instructions per invocation | 8,192 |
| Calls / call depth per invocation | 128 / 32 |
| Script-created tables / closures per invocation | 64 / 128 |
| Table values written per invocation | 256 |
| Maximum positive integral table key | 256 |

Module execution and nested calls share the invocation limits. The module's
first instruction is charged explicitly. List initialization charges every value,
including multiple returns; globals and upvalues use the same write checks.
Negative/fractional hash keys are allowed, with their writes and subsequent reads
bounded by the write/instruction limits. The fixed host-created input/library
tables and initial module closure are not script allocations. `pcall` cannot
catch, reset or bypass budget failures. The reached hook faults with sanitized
public hook/site/code information; earlier committed effects retain their owning
operation's failure semantics. There is no default-result fallback or retry.

Only `assert`, `error`, `pcall` and math `abs`, `ceil`, `floor`, `min`, `max` are
installed. Concatenation and varargs are rejected. There is no loader, iteration
API, string/table library, clock, RNG, file/network access, coroutine, player
client, dialog or mutation authority. Results must be one Boolean or finite,
integral signed-32-bit value inside the declared site interval.

These limits bound admitted script work and allocation operations. They are
**not** a .NET heap/RSS quota, an OS sandbox, a wall-clock deadline, or a promise
that arbitrary authored scripts cannot slow a large game. The runtime and its
compiler are trusted pinned dependencies. Actual allocation/JIT/GC costs remain
host-dependent. Elapsed time and allocated-byte measurements never decide a
gameplay result, so machine speed does not change replay outcomes.

## Why this execution model

The [work record](../m4a-desktop.md#ordinary-game-workload-measurements) compares
equivalent built-in/data/Lua rules through real native loads, UI observations,
full rounds and AI continuations. In the 49-city sample, the Lua fixture reaches
about 1,470 hooks per later round and 119 per repeated UI sweep. Measured medians
are approximately 65 ms per round and 1.8 ms per sweep; fresh invocation state is
included. The baseline is today's typed classic evaluator, not a removed inline
implementation. This is sufficient for the declared ordinary-game pilot scope.

An alternative primitive harness executes the same profile in separate processes
with a verified 128 MiB managed-heap limit. It shows no material steady-state speed
advantage: repeated calls measure about 18–19 µs in both modes, while a complete
cold primitive batch costs about 168–180 ms. Those results do not measure a warm
IPC round trip or qualify an asynchronous isolated gameplay adapter. They do not
prove a total-process memory cap. Such an adapter would require new continuation,
query and failure integration; M4a does not select or claim it. The existing
isolated **player-task** worker remains separate and is not used for rule calls.

The deterministic profile directly addresses the demonstrated allocation risks:
array growth now rejects before index 257, and table/closure/write bounds stop
accumulation. Repeated colliding-key reads stop at the instruction limit; the
measured 250-key read adversary costs about 4.8 ms/52 KB. Protected-error loops
allocate about 285 KB before their call limit. These are observed stress cases,
not universal worst-case latency or memory bounds. Expanding host capabilities,
resource limits, dependency versions or named hook sites requires renewed review,
native/WASM resource checks and workload measurements before acceptance.

## Reference workload budgets

These are regression acceptance targets for the authored fixtures and scripts
in `measure_rule_workloads.py` and `measure_rule_hooks.py`, using Release builds,
five fresh processes per mode, four game rounds and the pinned runtime. They are
not script timeouts or general requirements for every machine/world/script.
Compare medians on the same host without competing build/test jobs. A slower
platform must be measured and qualified explicitly; do not alter gameplay limits
automatically to pass these targets.

The qualification host is Linux x64 on an AMD Ryzen AI 9 HX 370 (12 cores,
24 logical CPUs), with SDK 11.0.100/runtime 11.0.0. The final source-bound runs
and verifier results are indexed in [the acceptance audit](../m4a-acceptance.md).

| Measured stage | 7-city target | 49-city target |
| --- | ---: | ---: |
| Cold load, any mode | ≤1,000 ms | ≤1,000 ms |
| First UI sweep, any mode | ≤50 ms | ≤50 ms |
| Repeated UI sweep, any mode | ≤0.5 ms | ≤4 ms |
| First full round, any mode | ≤400 ms | ≤400 ms |
| Later full round, any mode | ≤25 ms | ≤130 ms |
| Later AI continuations, any mode | ≤25 ms | ≤120 ms |
| Repeated UI sweep allocation, any mode | ≤320 KiB | ≤2 MiB |
| Later full-round allocation, any mode | ≤5 MiB | ≤32 MiB |
| Later AI continuation allocation, any mode | ≤4 MiB | ≤24 MiB |

Data-only repeated-query and later-round medians must also stay within 1.25 times
the classic time and 1.05 times its allocation. For the primitive numeric script,
repeated invocation targets are ≤35 µs and ≤20 KiB. Each sampled budget adversary
must stop at its expected deterministic error and stay within a median 10 ms and
512 KiB per invocation. The bounded collision-insertion probe uses the same
performance target but succeeds. These targets apply independently to the ordinary
and managed-heap-limited process samples.

Later-round medians pool rounds 1–3 over five processes; round 0 is separate.
AI values cover continuations that start under an AI owner, including gameplay
children. UI sweeps call observers without rendering. Allocations count bytes on
the simulation thread, not retained memory. Lua counts include the measurement
wrapper's dictionary increments. Exact query choices, per-round saves and final
RNG checkpoints must match across modes; the observations must preserve state/RNG.
The 49-city fixture reaches 16 sites; naval movement has separate correctness
coverage and is not performance-qualified by that fixture alone.

Run `python3 tools/dotnet/check_rule_hook_budgets.py WORKLOAD_RECEIPT RESOURCE_RECEIPT`
after collecting both reports as described in [BUILDING](../BUILDING.md).
The checker requires complete trial sets and current source/artifact identities,
then verifies equivalence and the numeric targets. Native/WASM shared checks remain
required adapter evidence. Browser product delivery and Windows/macOS qualification
remain outside this desktop-only milestone; no new claim is made for them here.
