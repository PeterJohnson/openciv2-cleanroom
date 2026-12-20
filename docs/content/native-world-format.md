# Native world/process container

`OC2WLD01` composes six exact logical components into a newly owned world/process
pair. It is the world portion of a native continuation, not a complete saved
session. RNG, session authority/counters/queues, pending operation/turn/task state,
content archives and event media bindings remain the enclosing owner's work.

Layout: eight ASCII magic bytes; six length-prefixed component blocks in this
order; SHA-256 of every preceding byte. Each length is a positive little-endian
i32 within the component's maximum, followed by that exact complete encoded
component (including its own magic and integrity suffix):

1. [OC2PRC01 process](native-process-format.md).
2. [OC2REC01–04 world records](native-world-records-format.md).
3. [OC2ENT01 entity backing](native-entities-format.md).
4. [OC2MAP01 map storage](native-map-format.md).
5. [OC2WRK01 workspaces](native-workspaces-format.md).
6. [OC2EST01 event state](native-event-state-format.md).

The maximum total is the sum of the six component maxima plus 64 bytes (magic,
six lengths and digest). Encode observes the trusted owner's coherent pair;
it never invokes mechanic callbacks or hooks. Decode verifies the outer stream
and each inner component and constructs the world against the decoded process's
fallback tile. It returns only after all components and trailing-input checks
succeed. Failure exposes no partial pair and never changes a live owner.

Optional executable bindings are explicitly supplied and checked by OC2PRC01.
No classic-load transformation, S01 entry effect, event dispatch, census rebuild,
identity renewal or rule reinstallation occurs. The caller must still validate
its complete admitted domain and restore matching continuation/authority before
play. Restored Event references and world lifetime are new identities; saved
numeric entity/event tokens and internal event string aliases are retained.

## Declared scenario values (version 2)

[OC2WLD02](scenario-variables.md#oc2var01-component) adds a seventh bounded component
for declared scenario values and uses OC2PRC02 for their immutable schema. The
world/process schemas must match. Empty-schema worlds retain unchanged version 1
output; the maximum supported container size includes the seventh block.
