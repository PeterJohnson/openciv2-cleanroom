# Native contact and creation checkpoints: OC2CON01

This component stores a supported `DiplomaticContactState`, `UnitCreationState`
or `ScenarioUnitCreationState`. It includes actual revelation, permission/event,
audience, exchange, research, treaty, conversation, gift, favor, proposal and
ally-help children. The owning world, process, RNG and Session authority are
separate. Decoding never executes gameplay or authorizes a reply. A caller must
restore against the matching world and service graph.

OC2CMD03 now admits this component for scenario creation commands, retaining the
prepared private prompt, accepted input, command identity and authority inside
full native-owner saves. OC2OWN05 and OC2ONE02 additionally join turn-event
creation through the Session event/trigger adapters. Graphical pending-creation
save qualification remains separate.

## Envelope and layouts

Eight ASCII bytes `OC2CON01` are followed by one root-kind byte, the root value,
and a 32-byte SHA-256 covering all preceding bytes. Kind 1 is contact, 2 is unit
creation, and 3 is scenario creation. Each decode entry point requires its own
kind. Trailing payload bytes, unknown kinds and checksum mismatches reject.

The [value schema](native-contact-state-schema.json) fixes every field's order,
type, nullability and variant tag. C# source changes do not discover new fields
at runtime. The generator reads only this checked-in schema and emits explicit
typed readers/writers; changing a layout requires a format/version review.
`python3 tools/dotnet/generate_contact_codec.py --check` checks the generated
source against that declared layout, ignoring formatter-owned whitespace.

All multibyte values are little endian. Primitive integer widths are their
declared C# widths. Booleans use one byte, exactly 0 or 1. Enums use signed i32;
byte-backed enums additionally reject values outside 0–255 instead of narrowing
them. Core validation owns admitted semantic enum values, preserving raw rule
domains where their contract permits them.

Reference records begin with a Boolean presence flag; present records then store
the schema's `fields` in order. Value records store those fields without a flag.
Nullable value types use a presence flag followed by the underlying value when
present. Abstract records use tag 0 for null and 1-based tags in `children` order;
a nonzero tag is followed by the concrete record, whose presence must be true.
Required fields and list elements cannot decode or encode as null.

Strings are i32 UTF-16 code-unit counts followed by little-endian u16 units;
−1 denotes null. This preserves embedded NUL and unpaired surrogates rather than
performing a lossy UTF-8 conversion. Lists are i32 element counts followed by
each element; −1 denotes null. Zero-count lists are distinct from null lists.
Record `constructor` and remaining init fields describe C# reconstruction only;
the ordered `fields` array defines the wire order.

## Limits and validation

The envelope is limited to 8 MiB including its checksum. Each string is limited
to 65,536 UTF-16 units, each list to 4,096 elements. Structural traversal admits
depths 0–255 and at most 65,536 nonprimitive value visits, counting records,
nullable values, enums, lists and abstract wrappers. Children increase depth by
one. These are checkpoint resource limits, not gameplay recursion guards.

Both encoding and decoding enforce structural limits before invoking recursive
core validators. Encoding checks field presence and concrete variants, then the
root's semantic validator. Decoding verifies the envelope, bounds every length
before allocation, reads owned values, requires exact payload consumption and
validates the root. Malformed data rejects with `InvalidDataException`. No world
mutation, RNG draw, event matching, allocation or prompt preparation occurs.

Existing bytes are stable under decode/re-encode. Actual continuation tests pass
serialized state through restoration and verify later gameplay, in addition to
format, corruption and resource-limit cases. This is native checkpoint regression
evidence, not original-game interoperability or graphical save qualification.
