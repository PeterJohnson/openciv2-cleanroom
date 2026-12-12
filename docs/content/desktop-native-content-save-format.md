# Desktop native content save: OC2DNC01

This desktop envelope stores an exact native-package owner without enabled
scenario scripts or player automation. It joins the existing OC2OWN checkpoint,
retained classic-resource observations and desktop view. It adds no Core pending
operation support. Unsupported operations, including pending city naming, still
reject before any output file is opened.

All integers are little endian. Eight ASCII bytes `OC2DNC01` precede:

1. i32 length and [native scenario owner](native-owner-state-format.md) image.
2. i32 length and [classic gameplay resources](classic-gameplay-resource-format.md).
3. Desktop view: cursor (two i32), nullable selected city, nullable pending city,
   nullable paradrop unit, nullable pending spaceship civilization, suppress-wonders
   Boolean, nullable selected unit, city-open Boolean, city-dirty Boolean. Fields
   use the same encodings as [OC2DSP01](desktop-single-player-save-format.md):
   presence bytes, u16 slots, u32 entity tokens and i32 civilization.
4. SHA-256 of all preceding bytes.

Boolean bytes must be 0 or 1. Each component obeys its codec limit; the complete
limit is the sum of those limits plus 128 bytes. Unknown versions, malformed
lengths, trailing bytes, failed integrity and invalid engine state reject.
Decoding is inert. An enabled scenario-script profile, activated script, scenario
authorization or player automation authorization rejects this envelope. Such
owners still need the task-aware save format and its explicit approval workflow;
a checksum never supplies authority. Disabled declared scripts remain disabled.

The desktop captures and encodes everything before opening atomic replacement.
Generated and loaded native-package games use this manual Save path unless their
automation host supplies a task-aware continuation. Existing classic/continuation
autosaves retain their own semantics. In particular, a rotating OC2SCN02
autosave uses the continuation loader and fresh seed. Both standalone paths
can export a new scenario from the current world, accepted edits and captured
media. Export restarts event definitions and requires new task consent.

Loading an OC2DNC01 manual save requires no original folder, fresh
seed or installation lookup. It restores OC2OWN directly, follows the pending
command and preserves accepted responses; it does not run F06, setup or turn entry.
Optional player-task selection after loading retains the automation host's normal
explicit-selection behavior. Native operation recording uses the existing native
scenario recorder; recorded replay does not execute a task interpreter.

Hotseat continues to use [OC2DHT](desktop-hotseat-save-format.md), including its
password gate and private desktop inputs. Browser product delivery remains deferred.
