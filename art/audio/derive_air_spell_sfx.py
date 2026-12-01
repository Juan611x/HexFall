"""Derive the Air (base spell) sounds from CC0 recordings picked by ear.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_air_spell_sfx.py <decoded-wav-dir> <third-party-root>

Source: "80 CC0 RPG SFX" by rubberduck, CC0 1.0 (https://opengameart.org/content/80-cc0-rpg-sfx). The pack
ships Ogg Vorbis; the three clips used here are first decoded to 16-bit PCM WAV (44.1 kHz stereo, no other
change) by importing them in Unity and writing AudioClip.GetData out, since the standard library has no Vorbis
decoder. Expected inputs in <decoded-wav-dir>: spell_fire_06.wav, spell_02.wav, spell_fire_01.wav.

Outputs (16-bit mono 48 kHz) under <third-party-root>/OpenGameArt/RubberduckRpgSfx/:
    AirOrbWhoosh.wav      "spell fire 06" (1.0 s magic whoosh that fades by itself); the orb plays it once on
                          launch.
    AirImpactTarget.wav   "spell 02" (0.55 s magic hit).
    AirImpactSurface.wav  "spell fire 01" trimmed to its 0.85 s burst (the rest is silence).
Each gets a 3 ms fade-in, a 60 ms fade-out and a peak of -1 dBFS.
"""

import math
import os
import struct
import sys
import wave

RATE = 48000


def load_mono_48k(path):
    w = wave.open(path)
    frames, rate, channels, width = w.getnframes(), w.getframerate(), w.getnchannels(), w.getsampwidth()
    raw = w.readframes(frames)
    w.close()
    if width != 2:
        sys.exit("expected 16-bit PCM in %s" % path)
    data = [v / 32768.0 for v in struct.unpack("<%dh" % (len(raw) // 2), raw)]
    mono = [sum(data[i:i + channels]) / channels for i in range(0, len(data), channels)]
    if not mono or max(abs(v) for v in mono) == 0:
        sys.exit("empty or silent source: %s" % path)
    step = rate / RATE
    out = []
    for i in range(int((len(mono) - 1) / step)):
        t = i * step
        k = int(t)
        f = t - k
        out.append(mono[k] * (1 - f) + mono[k + 1] * f)
    return out


def at(seconds):
    return int(round(seconds * RATE))


def finish(x, end=None):
    y = x[:at(end)] if end else x[:]
    fi, fo, n = at(0.003), at(0.06), len(y)
    for i in range(fi):
        y[i] *= i / fi
    for i in range(fo):
        y[n - fo + i] *= 1 - (i + 1) / fo
    g = 10 ** (-1 / 20.0) / max(abs(v) for v in y)
    return [v * g for v in y]


def save(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    w = wave.open(path, "wb")
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(RATE)
    w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))
    w.close()
    print("%-22s %.2f s  peak %.1f dBFS" % (os.path.basename(path), len(x) / RATE,
                                          20 * math.log10(max(abs(v) for v in x))))


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    src, root = sys.argv[1:]
    load = lambda n: load_mono_48k(os.path.join(src, n + ".wav"))
    out = os.path.join(root, "OpenGameArt", "RubberduckRpgSfx")
    save(os.path.join(out, "AirOrbWhoosh.wav"), finish(load("spell_fire_06")))
    save(os.path.join(out, "AirImpactTarget.wav"), finish(load("spell_02")))
    save(os.path.join(out, "AirImpactSurface.wav"), finish(load("spell_fire_01"), 0.85))


if __name__ == "__main__":
    main()
