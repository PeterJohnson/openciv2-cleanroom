# Desktop hotseat save: OC2DHT01

This profile persists a settled, authenticated hotseat input phase.
OC2HOT03 owners carrying player authority require a complete task envelope and
are rejected by this game-only profile on both encode and decode. It combines
the [OC2HOT01/02 engine](native-hotseat-owner-format.md),
[OC2GRC01 gameplay resources](classic-gameplay-resource-format.md), private
desktop inputs and paused N03 countdown. It contains no Lua VM, suspended
mechanic, pending handoff or scenario/player task. Ordinary custom rules are
supported. Task profiles and single-player fallback remain separate work.

Capture occurs on the serialized desktop owner lane. It does not run F06 save
preparation, advance the game, close windows, change the active player or consume
RNG. Complete encoding precedes opening the atomic replacement; short writes and
failed finalization report failure. Classic HOT export keeps its distinct F06
semantics. Native saves use `.oc2save` and the product admits this profile by its
magic, never by a nearby script or package.

## Field order

All integers are little endian. A flag is a single byte, exactly 0 or 1. An
optional value has a presence flag followed by its payload when present.

1. Eight ASCII bytes `OC2DHT01`.
2. i32 engine byte count, followed by OC2HOT01/02 bytes.
3. i32 resource byte count, followed by OC2GRC01 bytes.
4. Flag: prepare scenario text using the saved process's classic substitution
   state. Generated ordinary games retain their identity text preparation.
5. Cursor X and Y as i32 values.
6. Optional selected city, then optional pending city. Each is u16 slot + u32 token.
7. Optional paradrop unit (u16 slot).
8. Optional pending spaceship action (i32).
9. Suppress-wonders flag.
10. Optional selected unit (u16 slot + u32 token).
11. City-open flag, then city-dirty flag.
12. Timer: seconds (i32), blink (u32), elapsed 60 Hz ticks (u32), shown flag,
    registered flag, callback-pending flag, remaining callback milliseconds (i32).
13. SHA-256 of all preceding bytes, as 32 raw bytes.

Each nested codec's bounds and admission rules apply. Total bytes cannot exceed
their two maximum sizes plus 128 bytes. Negative/excessive lengths, invalid flags,
checksum failures and trailing bytes reject. Cursor and selected-city slot must
agree with the engine's saved input. Timer state requires registration when a
callback is pending; remaining delay is 0–500 ms and must be zero without a
pending callback. Decode has no filesystem, playback, interpreter or player
authority. Paths in OC2GRC01 are lookup identities, not permission to reopen files.

## Installation and resources

Generated, classic loaded and classic scenario hotseat games bind the same owned
resource set to live gameplay and native restoration. Setup still reads its
selected classic files; gameplay composition freezes names, preferences, future
mission/revolt/ransom text and declared sound alternatives. A failed resource
capture discards the candidate. Native restoration validates event lookup coverage
and creates a fresh graph from the saved world/rules/RNG; it does not rerun
F06 loading, S01 setup, N01 startup or scenario-loaded events.

The source game remains suspended while a candidate awaits its saved player's
password. Wrong passwords expose no private view. Cancellation or a failed
candidate preserves the source game. Successful authentication restores the view
and countdown, then permits installation. Time spent offline or authenticating
does not decrement the saved countdown. Subsequent native saves use the captured
resource set even if the original directories no longer exist.

The host's selected save directory remains the destination for preferences,
Hall of Fame and ordinary classic autosaves; loading a native game does not roll
back those application-wide files. Custom-rule autosaves use the separate
rule-bound HOT capsule and require classic content plus fresh seeds when loading.
This profile does not enable custom-rule
hotseat scenarios, player/scenario tasks, native scenario packages or unsupported
in-progress operation states.
