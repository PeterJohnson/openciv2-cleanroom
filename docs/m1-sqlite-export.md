# Optional SQLite analysis export

`oc2-sqlite export` defaults to the immutable stored snapshot used by
[inspection](m1-inspection.md). Alder Valley saves also support a
[loaded player view](#loaded-player-view). The game never loads an analysis
database as a save, checkpoint or replay.

## Build and run

SQLite is an optional native-only project. Core, Formats, Query, Session and the
base CLI do not depend on it. Build from the repository root:

```sh
python3 tools/dotnet/build_sqlite.py
dotnet restore solutions/OpenCiv2.Sqlite.slnx --locked-mode
dotnet build solutions/OpenCiv2.Sqlite.slnx -c Release --no-restore
dotnet src/OpenCiv2.Cli.Sqlite/bin/Release/net11.0/oc2-sqlite.dll export path/to/game.sav --sqlite analysis.sqlite
```

Use `python` on Windows and a native C compiler environment for the dependency.
`--archive PATH` selects an offline archive with the same mandatory hash check.
See [packaging](packaging.md) for self-contained archives, notices and extracted
package tests. The exporter rejects an existing destination and preserves source
files; cancellation/publication rules below remain part of its contract.

## Stored schema 1

The analysis schema is independently versioned as `openciv2-analysis/1`.
`PRAGMA user_version` is 1 and `PRAGMA application_id` is `0x4f433253`.
There is exactly one snapshot per export, identified by the SHA-256 of its input
bytes. All record and field keys include that snapshot identity.

| Table | Contents |
| --- | --- |
| `snapshots` | Source format/version/size, stored view, offline access, validation status and incomplete coverage flag. |
| `metadata` | Schema, completion, integer/text encodings, SQLite version, missing rules, identity meaning and absence of computed fields. |
| `records` | Section, numeric slot, physical ordinal, source offset, exact raw BLOB and stored provenance. Includes holes and empty trailing records. |
| `fields` | Stable field ordinal/name/type, value kind, exact integer text or raw BLOB. |
| `coverage` | Every present section, record count and exported flag. All decoded sections are exported. |
| `validation_checks` | Ordered names of checks actually performed. |
| `limitations` | Unavailable rules, loaded state, gameplay compatibility, code-page interpretation and retained/unknown semantics. |
| `diagnostics` | Ordered category/severity/code/field/absolute offset/message, matching inspection. |

`unit_slots` and `city_slots` views join each raw record to its exact token text.
`tiles` and `civilizations` views select their record sections. Other fields are
queried by joining `fields` with `records` on `(snapshot_id, section, slot)`.
These tables are stored projections: no token renewal, census rebuilding,
normalization or calculated gameplay columns run during export.

Every logical integer uses `fields.integer_decimal TEXT`, even when it fits
SQLite's signed integer type. This retains full `u64` values and makes the
encoding consistent. `type` retains the logical width/sign; `value_kind` is
`signed`, `unsigned`, `bytes` or `null`. A null optional field has SQL NULL in
both value columns. An empty byte field is a zero-length BLOB, distinct from
NULL. Classic strings remain BLOBs, including fixed-capacity NUL/tail bytes;
their contents are not declared UTF-8. Structural counts, ordinals, offsets and
slots fit signed SQLite INTEGER. No real-number conversion is used.

For example, with any independent SQLite client:

```sql
SELECT slot, token FROM unit_slots ORDER BY slot;
SELECT slot, integer_decimal AS retained_military_count
FROM fields WHERE section='civilizations' AND name='military_count' ORDER BY slot;
SELECT category, severity, field, byte_offset, message FROM diagnostics ORDER BY ordinal;
PRAGMA integrity_check;
```

Use a decimal/integer library for unsigned 64-bit analysis outside SQLite. Cast
only fields whose domain is known to fit its signed 64-bit INTEGER. Opening an
export for analysis neither requires nor changes the original installation.

## Compare two stored snapshots

Export two saves of the same game to new paths with `oc2-sqlite`, then open
the first database with an independent SQLite client.

```sh
oc2-sqlite export before.sav --sqlite before.sqlite --json
oc2-sqlite export after.sav --sqlite after.sqlite --json
sqlite3 -readonly before.sqlite
```

Attach the second export as `later`. Check both source hashes against the
receipts and verify the format, access and validation status before comparing
slots. Each export has its own snapshot ID.

```sql
ATTACH DATABASE 'after.sqlite' AS later;
SELECT 'before' AS sample, * FROM main.snapshots
UNION ALL SELECT 'after', * FROM later.snapshots;

SELECT a.slot, a.integer_decimal AS earlier_count, b.integer_decimal AS later_count
FROM main.fields AS a JOIN later.fields AS b USING (section, slot, name)
WHERE a.section = 'civilizations' AND a.name = 'military_count'
  AND a.integer_decimal IS NOT b.integer_decimal
ORDER BY a.slot;
```

The counts are stored values. The query only compares fields present in both
exports. To include added and removed slots, run the packaged
[compare-records.sql](../examples/sqlite/compare-records.sql) in the same
connection with `.read compare-records.sql` or paste its contents. It compares
raw bytes by section and slot. Moving identical bytes to a new file offset
does not count as a change. A reused unit or city slot can refer to a different
entity, so inspect the token before interpreting a change.

## Loaded player view

```sh
oc2-sqlite export alder.sav --view loaded --rules alder-valley --sqlite player.sqlite --json
```

The receipt identifies `openciv2-player-analysis/1`. Check `metadata` for
`schema`, `source_sha256`, `view=loaded`, `access=player`, `rules`, `observer`
and session identity. Both schemas use the same SQLite application ID and
user version. The loaded schema exposes `player`, `units`, `cities`,
`worked_tiles`, `tiles` and `advances` under the local player's visibility
rules. Loading can renew entity identities and rebuild counts. Use the stored
view for file comparisons. The library can also export a live local player
snapshot without a source file hash.

## Failure and cancellation boundary

The export library accepts only an owned immutable snapshot, a stop token and
an optional progress callback. It builds a private in-memory transaction and
returns an owned SQLite image only after completion, using SQLite's
[serialization API](https://www.sqlite.org/c3ref/serialize.html). It has no live
world, game callback or filesystem access. Memory use includes the snapshot,
database and serialized image; streaming export is not implemented.

The native I/O adapter writes that image to an exclusively created sibling
staging file, flushes/closes it, checks cancellation and publishes it without
replacement. Windows uses a move without `REPLACE_EXISTING`; POSIX uses a hard
link that fails if the destination exists. A competing creation therefore wins
without being overwritten. Unsupported filesystems or write failures return an
error. Tests inject failures and cancellation after partial staging writes.

The CLI handles interrupt/termination requests cooperatively while exporting and
writing. Normal failure/cancellation removes the staging file and publishes no
destination. A forced process kill or power loss may leave an explicitly named
`.oc2-tmp-*` staging file; it never constitutes a published export. There is no
claim of directory-entry durability across power loss. Cancellation observed
after the atomic publication point cannot unpublish a completed file. A later
standard-output error can also leave the completed database with exit 2.

## Evidence and remaining scope

The Python SQLite reader compares every exported field with lossless query JSON,
including full `u64`, negative/retained counts, high-bit tokens, holes, nulls and
empty BLOBs. It independently checks source bytes/hash, diagnostics, coverage,
foreign keys and database integrity. Tests cover existing/source/alias destinations,
failed paths, unsupported/malformed input and retained semantic errors.

The [original-file report](validation/README.md) records
28 exports (21 current saves and seven raw maps), exact byte reconstruction,
matching source hashes, unchanged inputs and independent SQLite integrity checks.
Three legacy files publish no output. Proprietary contents and derived databases
remain outside the repository. These are file observations, not original-program
execution or gameplay compatibility evidence. The
[local play driver](../tools/dotnet/run_local_play_native.py) checks the
separate Alder Valley loaded view against the player's observation.


Current C# sources and tests are mapped in [implementation coverage](testing/coverage.md).
Run the [native/browser and CLI checks](testing/README.md);
[validation status](validation/README.md) records executed evidence and remaining gates.
