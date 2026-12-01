"""Derive the air orb's soft wind loop from the CC0 air whoosh already in the repo.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_air_orb_loop.py <RubberduckRpgSfx-dir>

Source (no new downloads): AirOrbWhoosh.wav next to the output, itself derived by derive_air_spell_sfx.py from
"80 CC0 RPG SFX" by rubberduck (CC0 1.0, https://opengameart.org/content/80-cc0-rpg-sfx), 48 kHz mono 16-bit.

Output (16-bit mono 48 kHz), written next to its source:
    AirOrbWind.wav   8 s seamless loop: random 0.3 s Hann grains at 50 % overlap (fixed seed 11) from the body of the
                     whoosh (0.08-0.92 s), wrapped end-to-start so the loop repeats with no seam, then two cascaded
                     one-pole low-passes at about 1.1 kHz (run over the loop twice and the second pass kept, so the
                     filter state is continuous across the loop point) to turn the whoosh into a gentle airy rush, and a
                     slow swell (two whole cycles over the loop, 20 % deep) so it breathes; RMS to -20 dBFS. The in-game
                     level is set on the AudioSource.
"""

import math
import os
import random
import struct
import sys
import wave

RATE = 48000
CUTOFF_HZ = 1100.0
SWELL_CYCLES = 2
SWELL_DEPTH = 0.2


def load_mono(path):
    w = wave.open(path)
    frames, rate, channels, width = w.getnframes(), w.getframerate(), w.getnchannels(), w.getsampwidth()
    raw = w.readframes(frames)
    w.close()
    if rate != RATE or width != 2:
        sys.exit("expected 48 kHz 16-bit, got %d Hz / %d bytes in %s" % (rate, width, path))
    data = [v / 32768.0 for v in struct.unpack("<%dh" % (len(raw) // 2), raw)]
    mono = [sum(data[i:i + channels]) / channels for i in range(0, len(data), channels)]
    if not mono or max(abs(v) for v in mono) == 0:
        sys.exit("empty or silent source: %s" % path)
    return mono


def at(seconds):
    return int(round(seconds * RATE))


def granular_loop(sources, grain, length, seed):
    """Compose a seamless loop from random grains. `sources` is a list of (samples, start_s, end_s) spans.

    Hann grains at 50 % overlap sum to a constant gain; the overlap past `length` is wrapped onto the start, so the
    end flows into the beginning with no seam. A fixed seed keeps it deterministic.
    """
    rng = random.Random(seed)
    g, n = at(grain), at(length)
    hop = g // 2
    n -= n % hop
    window = [math.sin(math.pi * (i + 0.5) / g) ** 2 for i in range(g)]
    choices = []
    for samples, a, b in sources:
        if at(b) - at(a) < g or at(b) > len(samples):
            sys.exit("span %.2f-%.2f s is shorter than a %.2f s grain or past the source end" % (a, b, grain))
        choices += [(samples, s) for s in range(at(a), at(b) - g + 1, hop // 4)]
    out = [0.0] * (n + g)
    for p in range(0, n, hop):
        samples, s = rng.choice(choices)
        gain = rng.uniform(0.8, 1.0)
        for i in range(g):
            out[p + i] += samples[s + i] * window[i] * gain
    for i in range(g):
        out[i] += out[n + i]
    return out[:n]


def low_pass_loop(x, cutoff, poles=2):
    """Cascaded one-pole low-pass over a loop: filter two laps and keep the second, so the end meets the start."""
    a = 1.0 - math.exp(-2.0 * math.pi * cutoff / RATE)
    y = x + x
    for _ in range(poles):
        state = 0.0
        for i in range(len(y)):
            state += a * (y[i] - state)
            y[i] = state
    return y[len(x):]


def swell(x, cycles, depth):
    """Slow amplitude swell with a whole number of cycles, so it closes on itself."""
    n = len(x)
    return [v * (1.0 + depth * math.sin(2.0 * math.pi * cycles * i / n)) for i, v in enumerate(x)]


def rms(x, dbfs):
    level = math.sqrt(sum(v * v for v in x) / len(x))
    if level == 0:
        sys.exit("silent slice")
    y = [v * (10 ** (dbfs / 20.0) / level) for v in x]
    top = max(abs(v) for v in y)
    return [v * (0.95 / top) for v in y] if top > 0.95 else y


def save(path, x):
    w = wave.open(path, "wb")
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(RATE)
    w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))
    w.close()
    print("%-45s %.2f s  peak %.1f dBFS" % (os.path.relpath(path), len(x) / RATE,
                                          20 * math.log10(max(abs(v) for v in x))))


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    folder = sys.argv[1]
    whoosh = load_mono(os.path.join(folder, "AirOrbWhoosh.wav"))
    grains = granular_loop([(whoosh, 0.08, 0.92)], 0.3, 8.0, 11)
    wind = swell(low_pass_loop(grains, CUTOFF_HZ), SWELL_CYCLES, SWELL_DEPTH)
    save(os.path.join(folder, "AirOrbWind.wav"), rms(wind, -20))


if __name__ == "__main__":
    main()
