# Free stock media baseline

The default stock media is the reviewed data selection from
`PeterJohnson/openciv2-assets` revision
`8a51dc3835d33b68d322230c37d228e505320f44`. [media.json](media.json) pins
every selected file's size and SHA-256; [dependencies.json](../../dependencies.json)
also pins the inventory itself. This is independent of the unchanged graphics
release **2026.11.08.1**. The graphics ZIP does not contain these newer files.

| Content | Selected input | Coverage |
| --- | --- | --- |
| Sound effects | 22,050 Hz mono Ogg Vorbis | 78 classic `Sound/NAME.WAV` identities |
| Music | 48 kHz stereo Ogg Vorbis | Track 2–12, including the current CC0 replacement for track 11 |
| Wonder movie | Animated WebP plus separate Vorbis soundtrack | Pyramids, `WONDER00`; 854×480, 165 frames, 11 seconds |
| Diplomacy herald | Animated WebP and `heralds.txt` metadata | Russians, `HRLDRUS`; 356×598, 180 frames |

The 91 logical entries comprise 92 encoded media files and seven notices/metadata
files, totaling 37,765,784 bytes. Wonder captions are absent from the selected
movie's pixels. The host displays the title separately; gameplay presentations
must obtain localized names and effects from the selected rules/text.
WebP playback uses each encoded frame's duration (66/67 ms for the wonder and
83 ms for the herald); it does not impose the original AVI's frame numbering.
The herald's five closed segments are greeting 0–35, idle 36–71, pleased 72–107,
refusal 108–143 and angry 144–179. Room placement in the upstream metadata is
an optional layout hint, not a gameplay coordinate.

The publisher records CC0 sound sources and public-domain/CC0 music recordings.
The media's MIT notice, sound source credits, music credits and movie/herald
provenance accompany the staged files. These are publisher provenance records,
not independent original-game observations. No original media, reconstruction
code, upstream build scripts, authoring clips, stills or historical portraits
are selected. Original-derived review material is outside this selection.

## Selection and compatibility

Use free media for stock presentation. Explicit user-imported original files and
scenario-authored media remain supported inputs; preserve their identities,
captions, ranges and override precedence. A present empty or malformed override
must remain a diagnostic, never permission to play a different stock file.
Do not select an unrelated replacement for an unrecognized filename or movie.
Missing replacement content can be skipped with meaningful text retained.
Playback never decides game outcomes, answers prompts or alters random streams.

The desktop captures a free sound only when a newly acquired classic event's
known home `SOUND` fallback is absent. An explicitly selected original home file
or scenario override wins. The free Ogg is decoded independently and captured
as standard 16-bit PCM WAV in the existing resource envelope, including its
sample rate and channel order. Consequently old save/replay readers retain the
same WAV contract, restored owners never reopen stock paths, and older recorded
absences are not reinterpreted. Newly added editor sounds use the same policy.
The embedded baseline pins bind acquisition; no new classic save/wire fields exist.

Native scenario logical music tracks 2–12 use the free catalog by default.
[Classic music](desktop-options.md#settings-and-launch) selects local track files.
The active desktop game schedules the selected playlist, with mute/next controls. Explicit native
requests replace that selection; unavailable tracks report without substitution.
Private concealment, view detach and foreground movies suspend the stream. Classic
CD-drive emulation remains outside this implementation; the stock library is not
advertised as an installed CD. Cosmetic playback position and per-owner mute are
not native checkpoint fields. Native/classic explicitly authored WAV stays on
the existing PCM decoder; original AVI remains on the independent AVI provider.

## Acquisition and playback

Stage only the pinned selection, using either immutable raw data URLs or a local
asset checkout. No asset-repository code is executed:

```sh
python3 tools/stage_media.py
# Offline alternative:
python3 tools/stage_media.py --source /path/to/openciv2-assets
python3 tools/stage_media.py --verify
python3 tools/dotnet/build_audio.py
python3 tools/dotnet/build_video.py
dotnet build solutions/OpenCiv2.App.slnx -c Release --no-restore
```

Desktop builds verify and copy the selection and notices to `content/media`.
`-p:Oc2MediaDirectory=PATH` selects another verified staged directory; `--media
ROOT` selects one at launch. A source checkout must be staged first; only the
listed data files are copied. The desktop **Media…** control opens the stock
sound/music/movie library and can open explicit WAV, Ogg Vorbis, AVI or animated
WebP files. Play, Stop, replacement, closing the window and detached controls
use cancellation; callbacks check the current presentation before drawing.
Imported files in this picker have the file library's 32 MiB bound.

Ogg uses the pinned Linux FFmpeg provider with one Vorbis stream, mono/stereo,
8–192 kHz, at most 32 MiB encoded, ten minutes and 32M interleaved samples.
The enlarged PCM bound admits the longest stock track without resampling or
truncation and is shared by the native output bridge. Audio preparation has a
30-second deadline; provider processes and temporary files are reaped on failure.
Animated WebP uses the already pinned Skia codec, at most 128 MiB encoded,
1920×1080, 72,000 frames and ten minutes per selected range. It reconstructs
dependent frames, retains alpha, and synchronizes an optional separate soundtrack
to the selected range. AVI decoding and its existing tests remain intact.

Linux desktop is the supported Ogg delivery platform for this slice. Other
desktop hosts report unavailable Ogg decoding until their pinned provider is
delivered; browser media integration remains open. This does not qualify physical
speakers, A/V device synchronization or all automatic gameplay presentation flows.
C06 wonder completion now opens the selected movie automatically on desktop,
using the installed wonder name. Skip stops playback; Continue opens the requested
wonder Civilopedia help and releases the caller. Real choices and hotseat timer
expiry take priority. The native resource archive retains the selected video,
soundtrack and absences across source-free restores; transient playback is not
resumed. Actual private V05 audiences now embed the selected herald greeting and
one idle segment, with Skip/Replay independent of the diplomatic response.
The Russian replacement uses its own 0–35 and 36–71 ranges; original/scenario
AVIs retain P10's per-tribe ranges. All five authored ranges travel with captured
bytes across save/load and replay. Password concealment, dialog replacement and
hotseat timer expiry revoke playback. Decorative loops and response-specific
staging remain optional. Both available movies can also be played through the
media library.

## Validation and missing content

```sh
dotnet tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll \
  --media-checks build/media/runtime build/test-results/free-media.json
```

The check decodes every stock sound/music track, plays all frames of both movies
with silent audio, checks a closed frame range and cancellation, and exercises
classic fallback/override and source-free resource restoration. It is replacement
content and implementation regression evidence, not an original-game oracle.
Provider and UI tests also use independently authored fixtures.

The remaining 27 wonder movies, other 20 heralds, council movies and
opening/victory/defeat/space movies are absent from this baseline. Keep those
content gaps separate from codec, automatic caller and platform qualification.
