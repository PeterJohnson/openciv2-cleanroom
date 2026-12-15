// Linux test double for the oc2_audio ABI. Record exactly what NativeAudio
// submitted, without opening a speaker or recording any real device input.
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

// A held device consumes samples until cancellation. Record its lifetime
// separately from the PCM so silence cannot be mistaken for cancellation.
static void trace(char event) {
    const char *name = getenv("OC2_TEST_DEVICE_LOG");
    if (!name) return;
    FILE *out = fopen(name, "ab");
    if (!out) abort();
    fputc(event, out);
    fclose(out);
}

int oc2_audio_version(void) { return 11026; }

int oc2_audio_open(float *samples, int frames, int rate, int channels, int loop, void **device) {
    // Leave music outside this probe. Do not record or rapidly cycle tracks.
    if (loop || frames > 10 * rate) return -1;
    const char *output = getenv("OC2_TEST_PCM");
    if (!output) return -1;
    FILE *f = fopen(output, "ab");
    if (!f) return -1;
    int32_t header[] = {frames, rate, channels, loop};
    fwrite(header, sizeof(header), 1, f);
    fwrite(samples, sizeof(float), frames * channels, f);
    fclose(f);
    trace('O');
    *device = (void *)(uintptr_t)(getenv("OC2_TEST_HOLD") && samples[0] == 3000.0f / 32768 ? 2 : 1);
    return 0;
}
int oc2_audio_state(void *device) { return (uintptr_t)device == 1; }
uint64_t oc2_audio_clock(void *device) { static _Atomic uint64_t sample; return ++sample; }
void oc2_audio_close(void *device) { trace('C'); }
