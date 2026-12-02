# Accepted graphics archive: OC2GFX01

This native continuation/replay component retains accepted S04 source assets.
It is distinct from original-readable BMP export: a composed sheet can clip or
overlap oversized live sprites and exports only 63 unit-marker rows. It does not
contain pending pixel drafts, a renderer, file authority or original-game code.

All integers are little endian. The complete image is at most 8 MiB plus 64 KiB;
the sum of all sprite/backdrop pixel counts is at most 8,388,608. Pixels shared
by in-memory objects still count once per encoded occurrence. These limits are
checked before payload allocation during decoding and before publishing archives.

The encoding is:

1. Eight ASCII bytes `OC2GFX01`, then an i32 family count (0…5).
2. Families in strictly increasing ID order: CITIES=0, ICONS=1, TERRAIN1=2,
   TERRAIN2=3, UNITS=4. Each starts with its u8 ID, then 256 u32 RGB values
   in palette-slot order (each at most `0xffffff`).
3. Optional unit backdrop followed by optional tile backdrop. Each starts with
   a u8 Boolean; when present, the sprite encoding below immediately follows.
4. An i32 live-sprite count (at most 100), then records sorted by kind and cell.
   Each contains a u8 S04 kind (technology=0, cities=1, city miscellaneous=2,
   flags=3, buildings=4, cursor=5, explosions=6, terrain=7, overlays=8,
   coasts=9, terrain miscellaneous=10, units=11), a u16 cell, then a sprite.
   The exact complete live-cell set for that family is required: omit terrain
   cells 11…21 and flag cells 16…17; include cursor 0 and all 63 units.
5. An i32 marker count: 64 for UNITS, zero otherwise. Each marker is u8 X
   (0…63) and u8 Y (0…47). Row 63 is retained even though it has no sheet cell.
6. SHA-256 of all preceding bytes, as 32 raw bytes.

A sprite is u16 width (1…640), u16 height (1…480), u8 transparency key, then
exactly width×height bytes in top-down row-major order. Values are logical
classic palette slots, with no BMP offset or transparency normalization.
Backdrops retain their original color 9. Full dimensions, interior key pixels,
colors 0/1/254 and marker values are preserved exactly.

Unknown families/kinds, incomplete or duplicate live-cell sets, noncanonical
order, invalid palettes/dimensions/markers/presence flags, exceeded budgets,
truncation, trailing bytes and checksum failures reject the complete candidate.
Decode is inert. Snapshots own their palettes and immutable sprites; opening a
family returns a mutable copy that cannot alter the archive. Replacing a family
returns a new archive. Identity is SHA-256 of the canonical complete encoding.

OC2GRC02 carries nonempty graphics in desktop saves. OC2ENV03 carries initial
accepted graphics in native replay environments; ordinary OC2OMD01 can carry
OC2GRC02 resources. Recording subsequent graphics mutations requires its own
ordered command integration and is not implied by this format.
