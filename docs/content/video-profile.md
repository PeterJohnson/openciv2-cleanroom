# Native AVI decoding profile

The [free media baseline](free-media.md) also supports animated WebP through
Skia and a separate Vorbis soundtrack. The AVI input contract below remains
unchanged; the pinned provider additionally admits Ogg for standalone audio.

M5's `NativeVideoDecoder` implements the independent decoding boundary required
by P10's original-file input contract and §§7,9–10. The trusted host supplies
absolute paths to FFmpeg and ffprobe; authored content cannot select an executable
or add arguments. There is no PATH search, shell command, network source or
original-game implementation dependency. FFmpeg is a separate general-purpose
provider, not linked or copied into this repository.

The adapter copies supplied encoded bytes before yielding, writes a private
temporary AVI, probes it, prepares optional audio and streams owned top-down BGRA
frames. Callbacks receive the literal resource identity and caption. A requested
range includes both endpoints; an absent end selects the last declared frame.
Source frame numbers remain absolute; timestamps start at zero for the chosen
range. Reversed/negative/out-of-stream ranges fail explicitly. They are not
normalized, looped or replaced with unrelated media. Frame callbacks are awaited
in order, providing backpressure without buffering a whole decoded movie.

Admission currently requires RIFF AVI, one fixed-rate video stream and at most
one mono/stereo audio stream, with explicit zero start times. Bounds are 128 MiB
encoded input, 1920×1080 pixels, 1–120 frames/second, known frame count and ten
minutes per selected clip. Audio uses its declared 8–192 kHz sample rate and
channel count, with the existing 32M-interleaved-sample PCM bound. The adapter
trims audio to sample positions at or after the first frame time and before the
end of the last frame, using exact rational sample indices, converts to linear float PCM and clips
out-of-range amplitudes. Audio that ends before the selected range is absent;
no replacement sound is invented. Nonzero stream offsets and variable frame
rates are currently rejected. These are explicit admission limits, not claims
that all classic or scenario AVI files fit the profile.

Probe output is limited to 64 KiB. Error output is drained while retaining at
most 8 KiB. Individual FFmpeg allocations are capped at 64 MiB (this is not a
total native memory cap); video decoding uses one codec/filter thread. Preparation
has a 30-second deadline; callbacks and streaming share the clip duration plus
60 seconds. Callbacks must honor their cancellation token. Failure/cancellation
terminates and reaps the provider before deleting the captured input. A successful
decode means all requested frames were delivered, not that they were displayed
or heard. Decode errors and cancellation must never count as accepted gameplay.

The provider interface follows the official [FFmpeg command-line documentation](https://ffmpeg.org/ffmpeg.html),
[ffprobe JSON/stream inspection documentation](https://ffmpeg.org/ffprobe.html)
and [protocol allowlist documentation](https://ffmpeg.org/ffmpeg-protocols.html).
Only the file protocol is allowed for probing; decoding allows file and stdout
pipe. Input is explicitly demuxed as AVI. Codec algorithms are supplied by the
independent provider.

## Validation and remaining integration

The initial native qualification used Ubuntu's separately installed FFmpeg
`8.0.1-3ubuntu2`; that historical receipt retains its scope. Desktop Linux builds
now use the separately compiled FFmpeg `8.0.4` source release pinned by URL and
SHA-256 in `dependencies.json`. `tools/dotnet/build_video.py` builds both tools
with internal decoders, AVI/Ogg demuxing, raw BGRA/float PCM output and the required
trim/conversion filters. Only file/pipe protocols are enabled. Network support,
optional external libraries, GPL/nonfree/version-3 components and shared FFmpeg
libraries are disabled. The executables use the host OS C/math runtime; no
system FFmpeg installation is needed for decoding. Other hosts remain deferred.

Build before the desktop solution (C compiler, GNU make, binutils and Python
with safe tar extraction are required):

```sh
python3 tools/dotnet/build_video.py
# Offline: add --archive /path/to/ffmpeg-8.0.4.tar.xz
python3 tools/dotnet/build_video.py --verify
```

`--jobs` controls compilation concurrency (default at most eight).
`-p:Oc2VideoDirectory=PATH` selects another verified build. Linux desktop builds
verify the source/profile, both tool hashes and versions, linked OS libraries,
source archive, license, rebuild recipe and builder copy before copying them
into `video/` in build/publish output. The receipt is `oc2-video-build.json`.
Publication retains the exact unmodified source archive and recipe beside the
tools, and adds their notices and receipt to the normal dependency inventory.
Missing/changed files fail verification, including source or notice omissions.

The tools run as separate processes; the game does not link against FFmpeg.
The upstream [licensing documentation](https://ffmpeg.org/legal.html) describes
its LGPL and optional GPL components. This build disables the optional GPL,
nonfree and version-3 configuration and includes the full LGPL 2.1 notice,
source and exact build recipe. The recipe can rebuild the tools independently;
the copied builder is provenance and requires the repository's dependency pin
when invoked as a script.

`NativeVideoPlayer` implements `IPresentationVideo` with a monotonic presentation
clock, awaited frame delivery and the existing PCM audio service. It holds the
last frame for its full interval, observes audio completion and serializes
replacement requests until decoder/audio cancellation has finished. Missing audio
is reported without suppressing video. Failure returns an unavailable diagnostic;
playback never submits a game reply. The audio-only service still rejects
`MediaKind.Video`; video uses its separate service interface.

Native authored council chapters now use that service in the desktop decision
view. A private retained query checks the current command, interaction and seat
before returning already selected chapters. Repainting and replay do not prepare
advice or draw random values. Skip clears video while leaving the decision open;
category changes, accepted replies, detach and actual hotseat expiry cancel it.
Each queued frame checks its presentation generation, so late delivery cannot
cross a concealment boundary. Cold restoration uses captured clip bytes and waits
for seat authentication. Classic chapter ranges now bind the scenario/install VIDEO files captured by
`ClassicCouncilVideos`; saved owners and replay resources retain those bytes or
observed absence. Missing AVI bytes show an explicit unavailable status. Stock
anarchy/flavor selection, other media flows, physical audio/video alignment,
original council movie qualification and browser delivery remain open.

Run actual provider tests without a display, sound device or original media:

```sh
OC2_TEST_NATIVE_VIDEO=1 OC2_TEST_FFMPEG="$PWD/build/video/native/ffmpeg" \
  OC2_TEST_FFPROBE="$PWD/build/video/native/ffprobe" OC2_TEST_VIDEO_FIXTURE_FFMPEG=/usr/bin/ffmpeg \
  dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore \
  -- --filter-class '*NativeVideoTests'
```

The system FFmpeg in this command only encodes synthetic fixtures; the pinned
tools do all decoding/probing. Production tools do not include fixture encoders.
CI builds the provider and runs these focused cases on Linux.

Synthetic raw-video and Cinepak fixtures contain known red, green, blue and white
frames, with optional known PCM segments. Their expected pixels/sample ranges
are authored checks, not decoder snapshots or original-game observations. Tests
cover exact source ranges, audio boundaries, silent files, cancellation, callback
failure, malformed input, invalid ranges, paced playback, unavailable audio and
serialized replacement after cancellation.

The built adapter was also exercised against the supplied installation's
`LOSER.AVI`: Indeo 4, 320×120, 15 fps, 244 frames, no audio. All frames decoded
successfully. Its SHA-256 is
`a3c50995d3819de9957cf0f6bfdf27962ff10f5a73ebfae0960775c42b613581`.
The file stayed outside the repository and no game executable was consulted.
`build/test-results/m5-native-video-installed.json` records that smoke check.
The emitted frame hash is an implementation receipt, not an independent pixel
oracle or gameplay observation. Other original movies/codecs and physical playback still need qualification.
Synthetic desktop rendering does not establish original-media or speaker timing.
