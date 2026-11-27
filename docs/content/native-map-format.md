# Native spatial component v1

`OC2MAP01` preserves W01 logical spatial storage without a rebuild or F06 load
transformation. It is a component, not a complete saved owner. The process-owned
fallback tile is separate and remains bound to the destination process.

All integers are little-endian. The stream is the following fields in order,
then SHA-256 of every preceding byte. Maximum size is 4 MiB. All booleans and
optional-presence tags must be the canonical byte 0 or 1.

1. Eight ASCII magic bytes `OC2MAP01`.
2. Geometry presence tag; if present, i32 width and height. W01 Geometry admission
   applies: positive even width and positive height within signed 16-bit bounds,
   with area (`width / 2 * height`) in 1..32767.
3. Allocation boolean, then u16 pattern seed and u16 stored topology. Allocated
   storage requires geometry; released storage may retain geometry.
4. If allocated, `area` tile records. Each record contains terrain u8, river bool,
   resource-suppressed bool, features u8, claimant u8, region u8, revealed-to u8
   membership, fertility u8, then optional owner (tag plus present u8).
5. If allocated, seven remembered layers for civilizations 1..7, each with `area`
   u8 feature cells in storage order.
6. If allocated, four coarse layers, each with
   `((width + 3) / 4) * ((height + 3) / 4)` optional u8 cells. Null and zero are
   distinct; these layers are not recomputed during restoration.
7. Sixty-four regional summaries, each containing i16 land, fertile and water
   counts followed by u64 neighboring-water membership (bit n represents region n).
8. i32 barbarian remembered-backing length, then that many u8 feature cells.
   Its length is independent of current map allocation/area; the codec admits
   0..1,048,576 cells. This layer and regional summaries survive release.

Fixed layer lengths are derived from admitted geometry, not trusted stream
counts. Raw byte terrain/feature/owner values are retained, without terrain or
ownership repair. Unallocated storage carries no tile, remembered-player or
coarse layers. A never-allocated map has absent geometry; a released map may
retain it. Both cases are preserved.

Decode verifies the entire bounded stream and returns owned immutable lists.
`MapStorage.Restore` validates layer extents, stages all allocation/copying, then
swaps storage. A failure before that swap leaves the destination intact. Successful
installation invalidates its old storage identities and keeps its process fallback
binding. Repeated installations have independent mutable backing. The enclosing
owner still must bind and atomically install entity/global/process/RNG/event and
continuation components. This is a new native layout, not original-game evidence.
