"""Derive the Earth (rock) spell impact sounds from CC0 recordings picked by ear.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_rock_spell_sfx.py <decoded-wav-dir> <sse-whip-swishes-wav> <third-party-root>

Source: "75 CC0 breaking / falling / hit sfx" by rubberduck, CC0 1.0
(https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx). The pack ships Ogg Vorbis; the three clips
used here are first decoded to 16-bit PCM WAV (44.1 kHz stereo, no other change) by importing them in Unity
and writing AudioClip.GetData out, since the standard library has no Vorbis decoder. Expected inputs in
<decoded-wav-dir>: bfh1_rock_breaking_03.wav, bfh1_breaking_01.wav, bfh1_hit_08.wav.

Outputs (16-bit mono 48 kHz) under <third-party-root>/OpenGameArt/RubberduckBreakingFallingHit/:
    RockImpactSurface.wav  "rock breaking 03" with "breaking 01" laid 30 ms behind it (0.8 gain), so the
                           crack lands first and the longer debris rattle follows; peak -1 dBFS.
    RockImpactTarget.wav   "hit 08" as is (a short heavy thud); peak -1 dBFS.
Both get a 2 ms fade-in and a 20 ms fade-out so neither clicks.

Flight swishes, from "Whip swishes; several" of SSE Library: WEAPONS (USC Cinema / Sunset Editorial
Collection), CC0 1.0 (https://archive.org/details/SSE_Library_WEAPONS), 24-bit 48 kHz mono, under
<third-party-root>/InternetArchive/SSELibraryWeapons/:
    RockSwish1..6.wav  the six loudest single swishes of the take, found by onset detection on 10 ms RMS
                       (above -30 dBFS with 250-100 ms of
                       silence under -45 dBFS before it), each cut from 40 ms
                       before its onset to 0.7 s after, with a 5 ms fade-in and a linear fade over its
                       last 0.25 s; peak -3 dBFS. A rock plays one at random, once, on launch.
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
    return [mono[int(i * step)] * (1 - (i * step - int(i * step))) + mono[min(int(i * step) + 1, len(mono) - 1)] * (i * step - int(i * step))
            for i in range(int((len(mono) - 1) / step))]


def at(seconds):
    return int(round(seconds * RATE))


def load_mono_24(path):
    w = wave.open(path)
    frames, rate, channels, width = w.getnframes(), w.getframerate(), w.getnchannels(), w.getsampwidth()
    raw = w.readframes(frames)
    w.close()
    if rate != RATE or width != 3:
        sys.exit("expected 24-bit %d Hz in %s" % (RATE, path))
    data = [int.from_bytes(raw[i:i + 3], "little", signed=True) / 8388608.0 for i in range(0, len(raw), 3)]
    return [sum(data[i:i + channels]) / channels for i in range(0, len(data), channels)]


def swishes(x, count):
    """The `count` loudest isolated swishes: onsets where the 10 ms RMS goes above -30 dBFS and the
    stretch from 250 to 100 ms earlier stayed below -45 dBFS; returns (peak, start sample) by time."""
    hop = at(0.01)
    db = []
    for i in range(0, len(x) - hop, hop):
        r = math.sqrt(sum(v * v for v in x[i:i + hop]) / hop)
        db.append(20 * math.log10(r) if r > 0 else -120)
    found, last = [], -10 ** 9
    for k, d in enumerate(db):
        quiet_before = k >= 25 and max(db[k - 25:k - 10]) < -45
        if d > -30 and quiet_before and k - last > 30:
            start = k * hop
            seg = x[start:start + at(0.7)]
            found.append((max(abs(v) for v in seg), start))
            last = k
    if len(found) < count:
        sys.exit("only %d swishes found, %d needed" % (len(found), count))
    return sorted(sorted(found, reverse=True)[:count], key=lambda t: t[1])


def cut_swish(x, start):
    a = max(0, start - at(0.04))
    y = x[a:start + at(0.7)]
    fi, fo, n = at(0.005), at(0.25), len(y)
    for i in range(fi):
        y[i] *= i / fi
    for i in range(fo):
        y[n - fo + i] *= 1 - (i + 1) / fo
    return y


def mix(layers):
    """layers: (samples, offset seconds, gain)."""
    n = max(at(off) + len(x) for x, off, _ in layers)
    out = [0.0] * n
    for x, off, gain in layers:
        o = at(off)
        for i, v in enumerate(x):
            out[o + i] += v * gain
    return out


def fades(x, fade_in=0.002, fade_out=0.02):
    y = x[:]
    fi, fo, n = at(fade_in), at(fade_out), len(y)
    for i in range(fi):
        y[i] *= i / fi
    for i in range(fo):
        y[n - fo + i] *= 1 - (i + 1) / fo
    return y


def peak(x, dbfs):
    g = 10 ** (dbfs / 20.0) / max(abs(v) for v in x)
    return [v * g for v in x]


def save(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    w = wave.open(path, "wb")
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(RATE)
    w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(round(v * 32767))))) for v in x))
    w.close()
    print("%-30s %.2f s  peak %.1f dBFS" % (os.path.basename(path), len(x) / RATE,
                                          20 * math.log10(max(abs(v) for v in x))))


def main():
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    src, whip, root = sys.argv[1:]
    load = lambda n: load_mono_48k(os.path.join(src, n + ".wav"))
    out = os.path.join(root, "OpenGameArt", "RubberduckBreakingFallingHit")
    surface = mix([(load("bfh1_rock_breaking_03"), 0.0, 1.0), (load("bfh1_breaking_01"), 0.03, 0.8)])
    save(os.path.join(out, "RockImpactSurface.wav"), peak(fades(surface), -1))
    save(os.path.join(out, "RockImpactTarget.wav"), peak(fades(load("bfh1_hit_08")), -1))
    take = load_mono_24(whip)
    for n, (_, start) in enumerate(swishes(take, 6), 1):
        save(os.path.join(root, "InternetArchive", "SSELibraryWeapons", "RockSwish%d.wav" % n), peak(cut_swish(take, start), -3))


if __name__ == "__main__":
    main()
