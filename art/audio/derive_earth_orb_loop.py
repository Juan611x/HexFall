"""Derive the earth orb's low gravel/grind loop from CC0 rock sounds already in the repo.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_earth_orb_loop.py <RubberduckBreakingFallingHit-dir>

Sources (no new downloads): the two derived rock impacts next to the output, themselves from "75 CC0 breaking /
falling / hit sfx" by rubberduck (CC0 1.0, https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx),
48 kHz mono 16-bit WAVs:
    RockImpactSurface.wav   the debris part (0.25-1.09 s, after the initial crack) as 0.14 s grains
    RockImpactTarget.wav    the heavy thud (0.0-0.39 s) as 0.14 s grains, for the low rumble

Output (16-bit mono 48 kHz), written next to its sources:
    EarthGrind.wav   8 s seamless loop: random Hann grains at 50 % overlap (fixed seed 7) from the spans above, wrapped
                     end-to-start so the loop repeats with no seam, then two cascaded one-pole low-passes at about
                     700 Hz (run over the loop twice and the second pass kept, so the filter state is continuous across
                     the loop point) to turn the clatter into a low gravel grind; RMS to -18 dBFS. The in-game level is
                     set on the AudioSource.
"""

import math
import os
import random
import struct
import sys
import wave

RATE = 48000
CUTOFF_HZ = 700.0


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
    debris = load_mono(os.path.join(folder, "RockImpactSurface.wav"))
    thud = load_mono(os.path.join(folder, "RockImpactTarget.wav"))
    grains = granular_loop([(debris, 0.25, 1.09), (thud, 0.0, 0.39)], 0.14, 8.0, 7)
    save(os.path.join(folder, "EarthGrind.wav"), rms(low_pass_loop(grains, CUTOFF_HZ), -18))


if __name__ == "__main__":
    main()
