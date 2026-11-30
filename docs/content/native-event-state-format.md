# Native event state v1

`OC2EST01` retains the S02 collection's actual runtime identities, next identity,
Loaded flag, semantic operands and mutable string-sharing relationships. It is
separate from OC2EVT01/02's quiescent package/media snapshot. No F06 scalar narrowing,
classic text conversion, event execution or identity renewal occurs. Pending event
action/trigger continuations and package/media bindings remain separate owner state.

Layout: eight-byte magic; canonical Loaded u8 bool; NextIdentity u64; text-pool
count i32; pool texts; event count i32; event records; trailing SHA-256 of every
preceding byte. Integers are little-endian. Maximum size is 64 MiB, with 4,096
events and at most 143,360 pool strings. Text uses nonnegative i32 UTF-16 code-unit
length and u16 units, preserving NUL and isolated surrogates; at most 1,048,576
units per string. Absent and present empty strings differ.

An event record contains Identity u64, the EventValues fields below, then 35 i32
text references: -1 absent, otherwise a zero-based pool index. Pool ordering is
first use in event/field traversal. Every pool value is used, and first references
introduce consecutive indices; repeated references preserve aliases. Equal text
values in different pool slots remain independently mutable. Runtime IDs must be
positive and strictly increasing below NextIdentity; NextIdentity may be exhausted
(ulong maximum), but cannot be zero. Reset/empty collections retain their cursor.

Capture returns owned immutable payloads. Restore validates the complete snapshot,
allocates all Event/EventString backing, then replaces entries and next cursor.
Invalid typed snapshots leave the collection unchanged. Successful restore
invalidates old Event references. Repeated installations share no mutable backing.
The Loaded flag is installed only after successful collection restoration.

EventValues field order follows this table. All int fields and raw Trigger use
i32; all points contain X/Y i32. Every bool is a canonical u8 0/1.
Fixed arrays retain every entry, independently of
count operands. Actions are the 13 individual canonical bools in the second table.
The codec does not normalize unused fields or validate gameplay operands; complete
owner/domain admission still applies before execution.

| Field | Encoding |
| --- | --- |
| `Trigger` | `EventTrigger` |
| `Actions` | `EventActions` |
| `UnitType` | `int` |
| `WhoCiv` | `int` |
| `TalkerType` | `int` |
| `WhomCiv` | `int` |
| `ListenerType` | `int` |
| `Turn` | `int` |
| `Denominator` | `int` |
| `Technology` | `int` |
| `MoveOwnerCiv` | `int` |
| `MoveUnitType` | `int` |
| `MoveCount` | `int` |
| `MoveRectangle` | `MapPoint × 4` |
| `MoveTo` | `MapPoint` |
| `AggressionWhomCiv` | `int` |
| `AggressionWhoCiv` | `int` |
| `CreateOwnerCiv` | `int` |
| `CreateUnitType` | `int` |
| `CreateLocations` | `MapPoint × 10` |
| `CreateLocationCount` | `int` |
| `CreateVeteran` | `bool` |
| `AuxiliaryScalar` | `int` |
| `MoneyReceiverCiv` | `int` |
| `MoneyAmount` | `int` |
| `DenyNegotiation` | `bool` |
| `CdTrack` | `int` |
| `TerrainType` | `int` |
| `TerrainRectangle` | `MapPoint × 4` |
| `DestroyCiv` | `int` |
| `GiveTech` | `int` |
| `GiveTechCiv` | `int` |

| Action field | Encoding |
| --- | --- |
| `Text` | bool |
| `MoveUnit` | bool |
| `CreateUnit` | bool |
| `ChangeMoney` | bool |
| `PlayWaveFile` | bool |
| `MakeAggression` | bool |
| `JustOnce` | bool |
| `PlayCdTrack` | bool |
| `SuppressWonderMovies` | bool |
| `ChangeTerrain` | bool |
| `DestroyCivilization` | bool |
| `GiveTechnology` | bool |
| `Consumed` | bool |

## Text construction regression

The decoder constructs each pool value through the raw UTF-16 span constructor.
During shared native/WASM scenario replay validation, the WASM `char[]` string
constructor returned an empty string for a nine-character `event.wav` array
following two distinct empty pool entries. Diagnostic checks observed declared
length 9, array length 9 and resulting string length 0 before any event record
was decoded. The retained indices were correct; weakening media binding or
merging empty backings would lose state and is not a permitted repair.

`S02.native-event-text-restoration` exercises consecutive distinct empty values,
nonempty media names, Unicode, NUL and isolated surrogates, independent backing
mutation, repeated decoding and exact re-encoding. The shared Lua scenario replay
case also runs this regression before exercising the complete owner. The format,
checksums and media-resource admission rules are unchanged.
