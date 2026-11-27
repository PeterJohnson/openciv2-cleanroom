# Native entity component v1

`OC2ENT01` preserves complete logical unit/city backing, including holes and
records above the scan bound. It is not a saved owner. The enclosing format must
bind map/world, rules/process counters, events, RNG and commands/continuations.
Installation does not renew tokens, normalize links, recount units or execute
F06 load transformations. A saved reference to a retained token stays valid;
process token counters must also be restored before creating entities.

Layout: 8-byte ASCII magic; unit scan end and city scan end as little-endian i32;
2,048 unit records; 256 city records; SHA-256 of all preceding bytes. Scan ends
must be in 0..capacity. Maximum component size is 40 MiB. Records use the fields
below in order; fixed arrays are ascending-index sequences with no length prefix.
No CLR layout or classic record encoding is used.

Points have two signed 32-bit coordinates. Optional slots use a canonical u8 tag
(0 absent, 1 present), then a present slot as u16; null is distinct from 65535.
Civilization membership uses all eight bits of a u8. Unit flags use the F02/F06
semantic u16 mask; city flags use its semantic u32 mask and reject unassigned
bits. These flag helpers do not perform classic record conversion. Orders retain
signed byte values. Specialist kinds retain raw i32 values independently of the
u8 specialist count. Worked tiles and improvements are 21 and 40 canonical
boolean bytes, respectively. Source domain admission belongs to the owner;
scalar values and dangling/dead references are not repaired here.

City names use an i32 UTF-16 code-unit count followed by little-endian u16 units.
-1 retains a null payload from a default backing record; 0 is an empty string.
The limit is 65,536 code units per name. NUL, surrogate pairs and isolated
surrogates remain exact managed data. No classic code-page conversion occurs.
The UI/content consumers retain their own name/domain constraints.

| Unit field | Encoding | Count |
| --- | --- | --- |
| `Token` | u32 | 1 |
| `Position` | point | 1 |
| `Flags` | u16 semantic flags | 1 |
| `Type` | u8 | 1 |
| `Owner` | u8 | 1 |
| `Visibility` | u8 membership | 1 |
| `MovesUsed` | u8 | 1 |
| `Damage` | u8 | 1 |
| `LastDirection` | u8 | 1 |
| `AiTask` | u8 | 1 |
| `Counter` | u8 | 1 |
| `AuxiliaryTimer` | u8 | 1 |
| `Orders` | i8 enum | 1 |
| `Home` | optional city slot | 1 |
| `Destination` | point | 1 |
| `Carrier` | optional unit slot | 1 |
| `Previous` | optional unit slot | 1 |
| `Next` | optional unit slot | 1 |

| City field | Encoding | Count |
| --- | --- | --- |
| `Token` | u32 | 1 |
| `Position` | point | 1 |
| `Flags` | u32 semantic flags | 1 |
| `Owner` | u8 | 1 |
| `Founder` | u8 | 1 |
| `Size` | i8 | 1 |
| `TurnsCaptured` | u8 | 1 |
| `KnownTo` | u8 membership | 1 |
| `RememberedSize[i]` | u8 | 8 |
| `Specialists[i]` | i32 enum | 16 |
| `SpecialistCount` | u8 | 1 |
| `FoodBox` | i16 | 1 |
| `ShieldBox` | i16 | 1 |
| `BaseTrade` | i16 | 1 |
| `Name` | UTF-16 text | 1 |
| `WorkedTiles` | 21 booleans | 1 |
| `Improvements` | 40 booleans | 1 |
| `Production` | i8 | 1 |
| `RouteCount` | u8 | 1 |
| `Supplies[i]` | i8 | 3 |
| `Demands[i]` | i8 | 3 |
| `RouteGoods[i]` | i8 | 3 |
| `RoutePartners[i]` | optional city slot | 3 |
| `Science` | i16 | 1 |
| `Tax` | i16 | 1 |
| `Trade` | i16 | 1 |
| `TotalFood` | u8 | 1 |
| `TotalShields` | u8 | 1 |
| `Happy` | u8 | 1 |
| `Unhappy` | u8 | 1 |

Decode verifies size, magic, integrity, bounds, tags, complete records and no
trailing bytes before exposing an owned result. Apply copies value records and
immutable strings into the target pools without allocating or changing other
world fields. Decoded storage is not shared, and repeated installations are
independent. This new native format follows F02/U01 entity ownership, not an
original-game wire/file layout or independent compatibility observation.
