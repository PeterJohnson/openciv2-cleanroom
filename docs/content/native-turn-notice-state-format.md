# Human turn notices: OC2TNT01

This inert component retains F04 §8's invitation, council or tutorial boundary,
including an optional yielded P09 council. The enclosing owner retains the
matching world, process, RNGs, round command, accepted reply and private delivery.
Restoration does not run turn entry, upkeep, city selection, map centering or
opinion preparation.

The envelope contains eight ASCII bytes `OC2TNT01`, the fields below and a final
SHA-256 over every preceding byte. Its maximum length is 4 MiB. Integers are
little endian; flags accept only zero or one. Strings and nullable CityTarget
use the existing OC2OWN value encodings, including the 65,536 UTF-16-unit text
budget. Nullable fields and lists retain their existing markers.

| Field | Encoding |
| --- | --- |
| Owner | i32 civilization |
| Invocation | required string |
| Prior centering failure | flag |
| Notice variant | u8: 0 invitation, 1 council, 2 tutorial |
| Invitation fields | nullable CityTarget, required city name, i32 year |
| Council fields | nine i32: cities, population, units, disorder, gold, tax rate, science rate, research, wars; owner supplies civilization |
| Tutorial fields | i32 HumanTurnHint, nullable CityTarget |
| Visible prompt | required InteractionSpec |
| Prior council failure | required string; nonempty only during a later tutorial |
| Nested council present | flag |
| Nested council, when present | i32 byte count and complete [OC2CNL01](native-council-state-format.md) component, at most 2 MiB |

The notice variant and tutorial kind identify the continuation position. There
is no serialized iterator or interpreter. A restored invitation does not rerun
city draws or centering. Accepting it prepares the council once. A restored
council preserves its prepared advice and selections. Following its completion,
the Tutorial option is read at its original boundary. Later tutorial checks read
live state in the specified order; acknowledging the one-city or expansion
notice performs its deferred last-city-turn update exactly once, using the
current turn. Prior presentation failure survives as a failure marker, not an
exception object or callback.

Owner, selected target tokens, hint identity, choices, private recipient and child
identity are validated. A nested council requires a council notice, matching
actor and prompt, and no prior council failure. A stock summary is retained as
stock even when a restored host can supply authored councils for future entries.

## Round owners: OC2ONE13, OC2OWN17 and OC2HOT12

Each new mechanic version is selected only for a pending human start notice.
The old turn-entry event representations and every older byte layout remain
unchanged. Common round state retains completed-round count, current civilization,
failure and the segment's input-handled flag. Hotseat additionally retains its
saved AI actor byte and admitted civilization. The notice tail consists of a
`HumanMoved` flag followed by an i32 byte count and an OC2TNT01 component.
The next civilization is the current civilization plus one; fallback, human
movement and hotseat timer startup have not begun at this boundary.

OC2ONE13 uses the ordinary metadata layout, replacing its pending-round field
with: presence flag; CommandActor, CommandRequest, CommandDescriptor,
CommandUpdate and nullable OperationInput; common round fields; notice tail.
It appends the three shared rate holds after the ordinary trailing call string.
The existing player extension still retains exact frontend and automation cursors.

OC2OWN17 appends that same required pending-round record, the player extension
and three rate holds to base scenario metadata. Its human-input field is null.
The existing control and edited-event prefixes may enclose the new version.

OC2HOT12 uses the version 7 envelope flags, with the pending-host-round flag set.
Its pending round has the existing normal-seat, temporary-access, host command,
admitted civilization and common round fields, followed by the notice tail in
place of turn-entry-event fields. Exact player metadata and three rate holds
(including all-zero holds) remain present. The edited-event prefix is supported.

The round invocation must match the saved owner, completed-round count and
civilization. The prompt and any accepted reply belong to the current frontend's
participant and civilization. Hotseat requires the normal admitted seat, with no
temporary interjection. Restoration first authenticates that seat; neither the
notice nor queued work is exposed or advanced before authentication. Finishing
the notice reaches the original human-movement entry, including hotseat timer
startup there. Other live player/round/scenario work cannot compete.

These engine components do not replace the desktop resource, presentation, timer
or task archives in the enclosing save transaction. Classic authored council
binding and video playback remain separate integrations.
