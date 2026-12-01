"""Derive the Air (base spell) sounds from CC0 recordings of the SSE Libraries.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_air_spell_sfx.py <candidates-dir> <third-party-root>

Sources (USC Cinema / Sunset Editorial Collection, CC0 1.0, 24-bit 48 kHz mono), in <candidates-dir> with the
archive sub-folders flattened into "<LIBRARY>__<FOLDER>__<name>.wav":
    - SSE Library: MAGIC  "Spooky eerie ghost wind; synthesized tape", "Genie appearing from and returning to a
      bottle", "Descending magic scifi tone" (https://archive.org/details/SSE_Library_MAGIC)
    - SSE Library: SCIFI  "Magical force field", "Magneto with speed manipulations"
      (https://archive.org/details/SSE_Library_SCIFI)

Outputs (16-bit mono 48 kHz) under <third-party-root>/InternetArchive/SSELibraryMagic/:
    AirOrbWind.wav       seamless 12 s loop of the steady ghost wind (3.0-15.0 s, the 1 s after it crossfaded
                         into its start), RMS -20 dBFS: the orb's airy body in flight.
    AirOrbShimmer.wav    seamless 12 s loop of the force field (5.0-17.0 s, same crossfade), RMS -20 dBFS: a
                         magical shimmer laid quietly under the wind.
    AirImpactSurface.wav the first magneto zap (0.12-1.10 s) with the genie shimmer (5.2-6.4 s, 0.6 gain,
                         0.15 s fade-in) entering 80 ms later: the orb bursts and its motes sparkle away.
    AirImpactTarget.wav  the second magneto zap (2.02-2.72 s) over the descending magic tone (1.30-2.00 s,
                         0.7 gain): a heavier, draining hit.
Loops are crossfaded with equal power; impacts get a 3 ms fade-in, a fade-out over their last 0.35 / 0.15 s,
and a peak of -1 dBFS. The in-game level is set on the AudioSource and by the effects volume.
"""

import math
import os
import struct
import sys
import wave

RATE = 48000


def load(path):
    w = wave.open(path)
    frames, rate, channels, width = w.getnframes(), w.getframerate(), w.getnchannels(), w.getsampwidth()
    raw = w.readframes(frames)
    w.close()
    if rate != RATE or width != 3:
        sys.exit("expected 24-bit %d Hz in %s" % (RATE, path))
    data = [int.from_bytes(raw[i:i + 3], "little", signed=True) / 8388608.0 for i in range(0, len(raw), 3)]
    mono = [sum(data[i:i + channels]) / channels for i in range(0, len(data), channels)]
    if not mono or max(abs(v) for v in mono) == 0:
        sys.exit("empty or silent source: %s" % path)
    return mono


def at(seconds):
    return int(round(seconds * RATE))


def cut(x, start, end):
    if at(end) > len(x):
        sys.exit("cut %.2f-%.2f s past the end of a %.2f s source" % (start, end, len(x) / RATE))
    return x[at(start):at(end)]


def seamless_loop(x, start, end, crossfade):
    body = cut(x, start, end)
    tail = cut(x, end, end + crossfade)
    for i in range(len(tail)):
        t = (i + 0.5) / len(tail)
        body[i] = body[i] * math.sin(t * math.pi / 2) + tail[i] * math.cos(t * math.pi / 2)
    return body


def fade(x, fade_in, fade_out):
    y = x[:]
    fi, fo, n = at(fade_in), at(fade_out), len(y)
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


def rms(x, dbfs):
    level = math.sqrt(sum(v * v for v in x) / len(x))
    y = [v * (10 ** (dbfs / 20.0) / level) for v in x]
    top = max(abs(v) for v in y)
    return [v * (0.95 / top) for v in y] if top > 0.95 else y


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
    print("%-22s %.2f s  peak %.1f dBFS" % (os.path.basename(path), len(x) / RATE,
                                          20 * math.log10(max(abs(v) for v in x))))


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    src, root = sys.argv[1:]
    get = lambda name: load(os.path.join(src, name))
    out = os.path.join(root, "InternetArchive", "SSELibraryMagic")
    ghost = get("MAGIC__ELEMENTAL__MAGElem_Spooky eerie ghost wind; synthesized tape_CS_USC.wav")
    field = get("SCIFI__ENERGY__SCIEnrg_Magical force field_CS_USC.wav")
    magneto = get("SCIFI__ENERGY__SCIEnrg_Magneto with speed manipulations_CS_USC.wav")
    genie = get("MAGIC__SHIMMER__MAGShim_Genie appearing from and returning to a bottle_CS_USC.wav")
    tone = get("MAGIC__ELEMENTAL__MAGElem_Descending magic scifi tone_CS_USC.wav")

    save(os.path.join(out, "AirOrbWind.wav"), rms(seamless_loop(ghost, 3.0, 15.0, 1.0), -20))
    save(os.path.join(out, "AirOrbShimmer.wav"), rms(seamless_loop(field, 5.0, 17.0, 1.0), -20))
    sparkle = fade(cut(genie, 5.2, 6.4), 0.15, 0.0)
    surface = mix([(cut(magneto, 0.12, 1.10), 0.0, 1.0), (sparkle, 0.08, 0.6)])
    save(os.path.join(out, "AirImpactSurface.wav"), peak(fade(surface, 0.003, 0.35), -1))
    target = mix([(cut(magneto, 2.02, 2.72), 0.0, 1.0), (cut(tone, 1.30, 2.00), 0.0, 0.7)])
    save(os.path.join(out, "AirImpactTarget.wav"), peak(fade(target, 0.003, 0.15), -1))


if __name__ == "__main__":
    main()
