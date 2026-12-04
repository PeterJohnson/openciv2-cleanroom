# Native AVI decoding profile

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
channel count, with the existing 16M-interleaved-sample PCM bound. The adapter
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

The initial native qualification uses Ubuntu's separately installed FFmpeg
`8.0.1-3ubuntu2`, with `/usr/bin/ffmpeg` and `/usr/bin/ffprobe`. The local evidence
records version/configuration and executable hashes. This is not a pinned
redistributable dependency or a promise about other installed builds. Deployment
selection, verified packaging/notices, desktop frame/audio scheduling, semantic
completion/skip controls and council resource binding remain M5 work. The audio
service's `MediaKind.Video` result is still `Unavailable` until that integration.
Browser delivery remains deferred.

Run actual provider tests without a display, sound device or original media:

```sh
OC2_TEST_NATIVE_VIDEO=1 OC2_TEST_FFMPEG=/usr/bin/ffmpeg OC2_TEST_FFPROBE=/usr/bin/ffprobe \
  dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore \
  -- --filter-class '*NativeVideoTests'
```

Synthetic raw-video and Cinepak fixtures contain known red, green, blue and white
frames, with optional known PCM segments. Their expected pixels/sample ranges
are authored checks, not decoder snapshots or original-game observations. Tests
cover exact source ranges, audio boundaries, silent files, cancellation, callback
failure, malformed input, invalid ranges and subsequent reuse.

The built adapter was also exercised against the supplied installation's
`LOSER.AVI`: Indeo 4, 320×120, 15 fps, 244 frames, no audio. All frames decoded
successfully. Its SHA-256 is
`a3c50995d3819de9957cf0f6bfdf27962ff10f5a73ebfae0960775c42b613581`.
The file stayed outside the repository and no game executable was consulted.
`build/test-results/m5-native-video-installed.json` records that smoke check.
The emitted frame hash is an implementation receipt, not an independent pixel
oracle or gameplay observation. Other original movies/codecs and actual playback
still need qualification.
