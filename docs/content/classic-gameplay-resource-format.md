# Classic gameplay continuation resources: OC2GRC01–11

This native desktop component owns the external inputs consumed by
`ClassicGameplayContent`, `ClassicRansomText` and classic S02 wave actions.
It supplies future reads, including sections and sounds not yet used when the
snapshot was captured. It is not a complete hotseat save or a standalone native
content pack. The enclosing save must join it to engine, view, timer and task
state and validate the saved event collection before granting player access.

Capture uses the native resolver and the actual F03 filename/language conversion.
Both search and home layers are captured for `CITY`, explicit `CITYPREF.TXT` and
the selected mission filename. This retains city naming, preferences, ransom,
spy choices and revolt choices, including file/section fallback. Missing files
are explicit entries. The capture does not parse or execute gameplay text.
It also captures all three `COUNCIL0`/`COUNCIL1`/`COUNCIL2` files in the selected
language from both search and home, including unvisited opinions, future eras
and missing alternatives. `ClassicCouncilResources` compiles those retained
inputs through the actual F03/P09 reader. Captured era movies now bind to the
exact selected chapter ranges; capture and decoding do not play media. There is no `ANARCHY` text lookup.
Older envelopes without these entries remain loadable, but council preparation
reports uncaptured inputs instead of inventing missing-file observations or
reopening the filesystem. Partially captured council sets also remain unavailable.
This adds text entries within the existing encoding and limits, not a new version.
The same capture includes `MENU` in the selected language at both search/home
identities. `ClassicMenuResources` reads P05's fixed rows only from that snapshot;
missing files remain missing and older uncaptured MENU inputs are diagnosed.
Once the initial `GAME` lookup selects a stream, subsequent sections reuse it,
with F03 rewind. A missing later section retains preceding groups; a truncated
row sequence is rejected. Desktop save, load and replay use these retained inputs;
this addition does not change the resource codec version.
For every present wave name on an enabled sound action, it captures the exact S02
scenario and home
`directory + "\\SOUND\\" + name` lookups, deduplicating identical paths. Missing
waves are explicit; empty files differ from absence. No wave is decoded or played
by capture or decode. Native event resource bindings remain in their own package.

Capture should occur before composing the gameplay services which consume these
resources. Live and restored services must use that same owned set. A replay's
first-lookup log alone cannot supply this continuation contract. The resource
component does not silently freeze an already running graph with different eager
city-name/preference inputs. Product integration must preserve that boundary.

Paths and directory strings are opaque lookup identities on restoration. They
never authorize reopening files. Undeclared lookups fail explicitly. Returned
text streams use the same byte windows, CRLF conversion and physical offsets as
native F03 streams. Resource values own their bytes; callers receive no mutable
filesystem or storage capability. `ValidateEvents` rejects a saved event list
which asks for a wave outside the captured set.

## Encoding

All integer fields are little endian. A string is an i32 UTF-16 code-unit count
followed by that many u16 values, without a terminator. Strings cannot contain NUL
and are limited to 32,768 code units. The complete image is limited to 144 MiB plus the OC2GFX01 maximum, the
OC2CVD01, OC2WVD01, OC2HVD01, OC2EVD01 and OC2LVD01 maxima and six four-byte component lengths. Version 1 retains its previous component limits.

1. Eight ASCII bytes `OC2GRC01`, `OC2GRC02` when only accepted graphics are
   present, `OC2GRC03` for captured council inputs, `OC2GRC04` for wonder inputs,
   `OC2GRC05` for herald inputs, `OC2GRC06` for ending inputs, or `OC2GRC07` for launch inputs.
2. Eight strings, in order: native resolver working context; text working
   directory; text search directory; text home directory; text extension; mission
   filename; scenario media directory; home media directory.
3. An i32 byte length followed by the existing `OC2TXT01` text snapshot. Its
   limits and canonical lookup ordering apply unchanged. Every lookup's native
   working context must match field 2's first string. All required text layers
   must be present, including missing-file records.
4. An i32 wave count (0–128), followed by wave records in strictly increasing
   ordinal path order. Each record contains a path string and an i32 byte count;
   -1 means absent, otherwise exactly that many bytes follow. A present wave may
   be empty. Combined wave bytes cannot exceed 64 MiB.
5. Versions 2–7: i32 byte length and an [OC2GFX01 graphics archive](classic-asset-archive-format.md). Version 2 requires nonempty graphics; versions 3–7 permit an empty archive. Version 1 has no graphics field.
6. Versions 3–7: i32 byte length and an OC2CVD01 archive as defined below. Version 3 requires a captured set; versions 4–7 permit a legacy uncaptured council set.
7. Versions 4–7: i32 byte length and an OC2WVD01 wonder archive; version 4 requires a captured set.
8. Versions 5–7: i32 byte length and an OC2HVD01 herald archive; version 5 requires a captured set.
9. Versions 6–7: i32 byte length and an OC2EVD01 ending archive; version 6 requires a captured set.
10. Version 7: i32 byte length and a captured OC2LVD01 launch archive.
11. SHA-256 of all preceding bytes, as 32 raw bytes.

Duplicate paths, noncanonical order, invalid lengths, incomplete text coverage,
unknown versions, checksum failures and trailing data are rejected. Decode is
inert: it performs no filesystem access, playback, rule execution or player
authentication. Capture failures reject the new resource set rather than
publishing a partial archive.

## Accepted desktop event edits

An explicit desktop event-editor Finish can prepare additional classic wave
lookups before closing the editing session. It captures only new identities and
keeps all previous text, wave bytes and missing-file observations unchanged. Old
wave identities remain available for earlier replay frames. The existing count
and combined-byte limits apply to the complete replacement archive. Preparation
is atomic; failed reads or exceeded limits leave editing open for correction or
cancellation. The clamp-acknowledgement Finish performs no capture.

Successful Finish publishes the replacement to live media, save callbacks and
the native recording environment, even if subsequent EVENTS text output fails.
Native sound resource choices keep their package bindings and are not treated as
classic filenames. A deleted action's retained filename creates no active media
requirement. Reopening a save remains inert; it never recaptures resources. A
later explicit edit may capture a newly selected classic path, while finishing
without new identities works even after the original source directory is gone.

A trusted scenario-folder preview can also prepare a replacement scenario media
directory with its active classic wave alternatives. The text context and home
media directory stay fixed, and earlier wave identities remain for replay. Failed
archive preparation rejects the folder mutation before filesystem output. Once
S03 publishes its directory, the desktop publishes the prepared archive even when
mkdir or the initial SCN fails. No wire-format change or filesystem read is added
to restoring the resulting archive.


## Accepted graphics

Version 2 retains immutable accepted S04 family snapshots, including pixels,
live dimensions, keys, palettes, editor backdrops and all 64 unit-marker rows.
`WithGraphics` prepares a new resource value without changing the previous one.
Scenario-folder changes, additional wave capture and sound replacement preserve
this component. Restoring it performs no filesystem access or script execution.
Pending pixel drafts are not serialized. Empty graphics continue to encode as
OC2GRC01; a version 2 envelope containing an empty graphics archive is rejected.
Desktop editor authority, resource refresh and ordered graphics-edit replay are
separate integrations. This component alone does not enable those operations.


## Captured classic council movies

P09 §3 supplies the normal `council0.avi`, `council1.avi` and `council2.avi`
identities. Under P03's user-selected content-location policy, the desktop maps
these into `VIDEO` beneath the scenario and installation media directories,
with scenario before installation and the normal native case/relative resolver.
Original drive/CD discovery is not emulated. Stock anarchy movies have no authored
chapter ranges in the admitted council catalog and are not selected by this path.

Capture selects each era independently. A present scenario file, including an
empty or malformed one, prevents fallback; playback diagnoses unsupported media.
Absent files remain explicit entries and never authorize later filesystem reads.
All three selected files together are bounded to 128 MiB. Capture reads exact
bytes and rejects growth, read errors and exceeded limits before publication.
This bound is independent of decoding's dimensions, duration and codec profile.
Future commands and cold restores use the same immutable source bytes. Editor
wave/graphics publications and scenario-folder changes preserve this initial
council set, just as they preserve its original council text context.

`OC2CVD01` contains eight ASCII magic bytes, an i32 count (zero for legacy
uncaptured input or three for captured eras), then era-ordered records. Each record
contains the standard i32/u16 path string and an i32 byte length (`-1` absent,
otherwise including zero), followed by its bytes. SHA-256 of all preceding bytes
closes the component. The maximum is 128 MiB plus three maximum path/length
records and 44 bytes. Partial counts, invalid lengths/paths, over-budget payloads,
checksums and trailing data reject. Decode is inert. OC2GRC03 requires three
entries; older GRC versions retain an uncaptured empty movie set and remain
canonically writable in their original format.

`ClassicCouncilResources.Prepare` resolves each declared era to a captured video
resource, retaining its exact start/end operands even when they are reversed.
Caption, condition, response identity and random interpretation are unchanged.
No media bytes means no clip; the desktop reports unavailable video while
preserving the advice and choices. Pending council saves keep the same resource
closure. Ordinary replay media and native replay environments retain it too.


## Captured wonder movies

P10 wonder completion selects `VIDEO/WONDER00.AVI` through `WONDER27.AVI`,
scenario before installation, with the native case/relative resolver. First
present wins, including empty or malformed files. The stock free-media catalog
fills only absent selections at acquisition time; its Pyramids entry carries
animated WebP bytes and a separate encoded Ogg soundtrack. Restoring never
reselects stock content or reopens a path. Explicit scenario-folder selection
captures its new movie alternatives; unrelated wave/graphics edits preserve
existing selections. No-file native startup creates explicit absences without
filesystem lookups before applying stock fallback.

OC2WVD01 contains eight ASCII signature bytes, an i32 entry count (0 for legacy
uncaptured or 28 for captured), followed by records in wonder-index order. Each
record contains a path string, a nullable video blob and a nullable soundtrack
blob. Each blob is an i32 byte count (-1 absent, 0 present-empty) and that many
bytes. A soundtrack requires a present video. SHA-256 of all preceding bytes
ends the component. Combined video and soundtrack payloads are limited to
128 MiB; path strings use the enclosing string rules. Invalid counts, lengths,
checksums and trailing bytes reject the component. An OC2GRC04 envelope requires
all 28 entries. Older resource versions keep their original canonical encoding.

This archive retains selected input content, not playback position. Desktop
movie requests are cosmetic and discarded on owner restoration; completed C06
effects remain in the engine save. Unsupported gameplay save boundaries remain
unsupported. There is no new Core movie checkpoint or gameplay response.


## Captured ending movies

P10's two AVI inputs are captured from the selected installation home:
`LOSER.AVI` for defeat and `VIDEO/WINWIN.AVI` for successful arrival. The native
resolver preserves relative and case-insensitive lookup behavior. Defeat does not
search a scenario subdirectory. Competing arrival and conquest have no AVI mapping.
Missing files, present-empty files and legacy uncaptured input remain distinct.
No stock movie is invented. Changes to graphics, waves or scenario folders retain
these installation-bound selections. Restoration never opens stored paths.

OC2EVD01 has its eight-byte signature, an i32 entry count (zero for legacy
uncaptured or two for captured), then defeat and arrival records. Each record is
an enclosing-format path string, a nullable video blob and nullable soundtrack
blob. Blobs have an i32 length (-1 absent, zero empty) followed by that many bytes;
a soundtrack requires a video. SHA-256 of all preceding bytes ends the component.
Combined payloads are limited to 128 MiB, and the component maximum is
`128 MiB + 2 * (32768 * 2 + 12) + 44` bytes. Invalid counts, lengths, paths,
checksums, over-budget payloads and trailing data reject.

OC2GRC06 appends an i32 length and captured OC2EVD01 component after OC2HVD01.
Earlier council, wonder and herald components may be legacy uncaptured sets.
The envelope maximum adds `ClassicEndingVideos.MaximumBytes + 4` to the version-5
bound. Old versions remain canonical and do not acquire ending resources during
restoration. The same closure travels through ordinary replay and native replay
environments. Playback position is cosmetic; pending V08 outcomes remain unsavable.
Presentation may show the complete movie alongside retained captions without
reproducing original background-resource composition or caption frame timing.


## Captured spaceship launch movie

P10's supported classic launch input is `VIDEO/LAUNCH.AVI` under the selected
installation home. It is captured without scenario-folder substitution. Missing,
present-empty and legacy uncaptured are distinct, and restoration never probes
stored paths. Native packages instead select `spaceship.launch-video`.

OC2LVD01 uses its eight-byte signature, i32 count (zero legacy uncaptured or one
captured), and one record when captured: enclosing-format path, nullable video
blob and nullable soundtrack blob. Each blob uses an i32 length (-1 absent, zero
empty) and bytes; a soundtrack requires video. The final 32 bytes are SHA-256 of
all preceding bytes. Combined payload is at most 64 MiB; component maximum is
`64 MiB + (32768 * 2 + 12) + 44`. Invalid count, path, length, checksum, trailing
bytes and aggregate overflow reject.

OC2GRC07 appends an i32 length and captured OC2LVD01 after OC2EVD01. Earlier media
components may be uncaptured. The enclosing bound adds
`ClassicLaunchVideos.MaximumBytes + 4` to version 6. Earlier envelopes retain
canonical encoding and no implicit launch lookup. Graphics/wave replacement and
scenario-folder refresh preserve this selected home input. The archive contains
media, not a pending-launch checkpoint.

### OC2GRC08 desktop artwork

Version 08 extends the 07 body immediately before its SHA-256, under the
same aggregate limit. Launch media can be uncaptured in this version.
An i32 count (0–8) precedes selected P03 sheets in resolver order.
Each has a resource identity string (scenario/NAME.BMP, scenario/NAME.GIF
or installation/NAME.GIF), i32 byte length (1–4194304) and the exact indexed
file. An i32 count (0–20) precedes rejected candidates, each represented
by its logical identity string. Resolver traversal must consume both lists
exactly, with valid format and dimensions for each selected sheet. All other
inputs are absent. Opening failures and invalid files both replay as a
rejection, without retaining paths or invalid bytes. No machine setting
is restored. The accepted graphics archive still applies last. Versions
01–07 retain their existing meaning.

The rejection list is followed by i32 illustration count (0–384), then
strictly ordinal-sorted identifier strings, i32 PNG lengths and PNG bytes.
A length of −1 marks a rejected illustration, including a single
`desktop-art.json` rejection for an invalid index. Otherwise require 1–4194304
bytes, 32 MiB aggregate, a known identifier, the AtlasPng profile and
24 million decoded pixels aggregate. Never follow names during recovery.
Older readers reject the new magic. Classic SAV/HOT layouts are unchanged.

### M5c desktop bases

OC2GRC09 extends 07 and OC2ENV10 extends 08 (desktop checkpoint replay).
After launch media write an I32 artwork flag (0 or 1), the existing artwork
block if present, then a common selection block before the existing integrity
trailer, if any. Ordinary replay retains its nested gameplay envelope.
Older readers reject these signatures. Older saves and recordings have no
selection block and acquire nothing. Existing total envelope limits apply.

Write two I32 choices (effects, articles, each 0 game, 1 OpenCiv2, 2
installation), then an I32 count and strictly ordinal unique logical keys
(existing text encoding). Each key has an I32 status/length and, for
nonnegative lengths, exactly that many bytes. -1 means absent, -2 failed
read, 0 present empty. Require exactly DESCRIBE and PEDIA for installed
articles (active extension implicit, 8 MiB each), and the S04 unit WAV
leaves for installed effects (32 MiB combined). No other files. Finish
with a counted, strictly sorted unique subset of S04 leaves whose captured
scenario paths take precedence even when home and scenario coincide
(package declarations and accepted edits). No installation path. SHA-256
identities and decoder diagnostics are derived from the retained inputs.

### OC2GRC10 Modern base for classic save imports

Version 10 extends version 9. After the desktop selection block and before
the integrity trailer, write a positive I32 byte count (at most 4 MiB) and
the selected Modern base as an `OC2PACK1` archive. Validate the archive
and the bundled English content profile. The outer size limit is unchanged.
The archive supplies fallback data only. Classic world state, events and
installed rules retain their own authority. No scripts run from this archive.

The save directory is the physical search and home directory for this
import. Local WAV overrides are retained in the version 9 override list.
Local Civilopedia files precede the selected article base. Captured local
city lists precede the archived stock lists. The desktop uses the same
inputs on native restoration and ordinary replay without reopening the
original directory. With default priorities, imports with an explicit
data folder keep version 9. Older readers reject version 10. Classic SAV
and HOT layouts are unchanged.

### OC2GRC11 Classic save category choices

Use version 11 only when a classic import ignores one or more local
categories. Follow version 9 through the desktop selection block. Write
one I32 mask before the integrity trailer. Bits 0–3 respectively skip local
artwork, ordinary sound effects, Civilopedia files and `RULES.TXT`. At least
one must be set. Bit 4 indicates that the version 10 byte count and Modern
archive follow the mask. Reject all other bits. The archive size limit and
validation are unchanged.

Selection takes place at load time. Ignoring ordinary effects never removes
waves required by scenario events. The rules bit also controls startup
during ordinary replay. In-game presentation changes are temporary and do
not rewrite the captured inputs. Versions 1–10 retain their old behavior.
