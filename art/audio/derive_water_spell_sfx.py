"""Derive the Water spell sounds from CC0 recordings picked by ear.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_water_spell_sfx.py <sse-library-water-dir> <output-root>

Source:
    - "SSE Library: WATER" (USC Cinema / Sunset Editorial Collection), CC0 1.0
      (https://archive.org/details/SSE_Library_WATER): 24-bit 48 kHz mono WAVs. The extracted folder
      flattens the archive's sub-folders into "<FOLDER>__<name>.wav".

Outputs (16-bit mono 48 kHz), written under <output-root>/SSELibraryWater/:
    WaterJet.wav  seamless loop for the water beam: 12 s of the steady "large water flowing movement"
                  (4.0-16.0 s; the recording sits within 1.5 dB from 3.5 s on), the 1 s after it crossfaded
                  (equal power) into its start; RMS to -18 dBFS.
    WaterHitTarget.wav   8 s loop composed from random 0.25 s grains of the splashiest stretches of
                         "Swimming in pool" (0.6-3.7, 5.6-6.1, 6.6-8.0 s): water striking a body.
    WaterHitSurface.wav  10 s loop composed from random 0.5 s grains of "Water fountain; decorative;
                         courtyard" (1.0-22.5 s): water pounding on stone.
Both impact loops use Hann grains at 50 % overlap, wrapped end-to-start so they repeat seamlessly, with a
fixed seed; RMS to -18 dBFS. The in-game level is set on the AudioSource.
"""

import math
import os
import random
import struct
import sys
import wave

RATE = 48000


def load_mono(path):
    w = wave.open(path)
    frames, rate, channels, width = w.getnframes(), w.getframerate(), w.getnchannels(), w.getsampwidth()
    raw = w.readframes(frames)
    w.close()
    if rate != RATE:
        sys.exit("expected %d Hz, got %d in %s" % (RATE, rate, path))
    if width == 2:
        data = [v / 32768.0 for v in struct.unpack("<%dh" % (len(raw) // 2), raw)]
    elif width == 3:
        data = [int.from_bytes(raw[i:i + 3], "little", signed=True) / 8388608.0 for i in range(0, len(raw), 3)]
    else:
        sys.exit("unsupported sample width %d in %s" % (width, path))
    mono = [sum(data[i:i + channels]) / channels for i in range(0, len(data), channels)]
    if not mono or max(abs(v) for v in mono) == 0:
        sys.exit("empty or silent source: %s" % path)
    return mono


def at(seconds):
    return int(round(seconds * RATE))


def seamless_loop(x, start, end, crossfade):
    """Keep [start, end) and blend the `crossfade` seconds that follow `end` into its start."""
    body = x[at(start):at(end)]
    tail = x[at(end):at(end) + at(crossfade)]
    if len(tail) < at(crossfade):
        sys.exit("source too short for a %.1f s crossfade after %.1f s" % (crossfade, end))
    for i in range(len(tail)):
        t = (i + 0.5) / len(tail)
        body[i] = body[i] * math.sin(t * math.pi / 2) + tail[i] * math.cos(t * math.pi / 2)
    return body


def granular_loop(x, spans, grain, length, seed):
    """Compose a seamless loop from random grains of the given (start, end) spans.

    Hann grains at 50 % overlap sum to a constant gain; the overlap past `length` is wrapped onto the
    start, so the end flows into the beginning with no seam. A fixed seed keeps it deterministic.
    """
    rng = random.Random(seed)
    g, n = at(grain), at(length)
    hop = g // 2
    n -= n % hop  # a whole number of hops keeps the overlap even across the wrap
    window = [math.sin(math.pi * (i + 0.5) / g) ** 2 for i in range(g)]
    starts = [s for a, b in spans for s in range(at(a), at(b) - g, hop // 4)]
    if not starts:
        sys.exit("spans too short for %.2f s grains" % grain)
    out = [0.0] * (n + g)
    for p in range(0, n, hop):
        s = rng.choice(starts)
        gain = rng.uniform(0.8, 1.0)
        for i in range(g):
            out[p + i] += x[s + i] * window[i] * gain
    for i in range(g):
        out[i] += out[n + i]
    return out[:n]


def rms(x, dbfs):
    level = math.sqrt(sum(v * v for v in x) / len(x))
    if level == 0:
        sys.exit("silent slice")
    y = [v * (10 ** (dbfs / 20.0) / level) for v in x]
    top = max(abs(v) for v in y)
    return [v * (0.95 / top) for v in y] if top > 0.95 else y


def save(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    w = wave.open(path, "wb")
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(RATE)
    w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))
    w.close()
    print("%-45s %.2f s  peak %.1f dBFS" % (os.path.relpath(path), len(x) / RATE,
                                          20 * math.log10(max(abs(v) for v in x))))


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    library, root = sys.argv[1:]
    flow = load_mono(os.path.join(library, "FLOW__WATRFlow_large water flowing movement_CS_USC.wav"))
    save(os.path.join(root, "SSELibraryWater", "WaterJet.wav"), rms(seamless_loop(flow, 4.0, 16.0, 1.0), -18))
    pool = load_mono(os.path.join(library, "SPLASH__WATRSplsh_Swimming in pool_CS_USC.wav"))
    save(os.path.join(root, "SSELibraryWater", "WaterHitTarget.wav"),
         rms(granular_loop(pool, [(0.6, 3.7), (5.6, 6.1), (6.6, 8.0)], 0.25, 8.0, 11), -18))
    fountain = load_mono(os.path.join(library, "FOUNTAIN__WATRFoun_Water fountain; decorative; courtyard_CS_USC.wav"))
    save(os.path.join(root, "SSELibraryWater", "WaterHitSurface.wav"),
         rms(granular_loop(fountain, [(1.0, 22.5)], 0.5, 10.0, 5), -18))


if __name__ == "__main__":
    main()
