"""Derive the Fire spell sounds from two CC0 sources picked by ear.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_fire_spell_sfx.py <legit-fire-staff-wavs-dir> <jm-fireball-wav> <output-root>

Sources:
    - "Fire Staff Sound Effects" by LEGIT Audio, CC0 1.0
      (https://opengameart.org/content/fire-staff-sound-effects): 24-bit 96 kHz stereo WAVs.
    - "JM FX Fireball 01" by Julien Matthey (Freesound 105016), CC0 1.0
      (https://opengameart.org/content/fireball-1): 16-bit 44.1 kHz stereo WAV.

Outputs (16-bit mono 48 kHz), written under <output-root>:
    LegitAudioFireStaff/FireballFlames.wav     seamless loop: 4 s of steady crackle from "Fire Staff 22"
                                               (3.0-7.0 s), the 0.5 s after it crossfaded (equal power) into
                                               its start; RMS to -20 dBFS.
    LegitAudioFireStaff/FireImpactSurface.wav  "Fire Staff 11" trimmed to its 1.10 s burst, 0.25 s fade-out.
    LegitAudioFireStaff/FireImpactTarget.wav   "Fire Staff 9" trimmed to its 1.45 s burst, 0.30 s fade-out.
    JulienMatthey/FireballWhoosh.wav           seamless loop of the whole whoosh: 0.05-1.55 s kept, the
                                               0.3 s fading tail after it crossfaded (equal power) into its
                                               start, so the swell repeats without a gap.
One-shots are peak-normalised to -1 dBFS and the whoosh to -3 dBFS; the in-game level is set on each
AudioSource (kept low so the sounds support the action rather than lead it) and by the effects volume.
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
    if width == 2:
        data = [v / 32768.0 for v in struct.unpack("<%dh" % (len(raw) // 2), raw)]
    elif width == 3:
        data = [int.from_bytes(raw[i:i + 3], "little", signed=True) / 8388608.0 for i in range(0, len(raw), 3)]
    else:
        sys.exit("unsupported sample width %d in %s" % (width, path))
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


def oneshot(x, end, fade_out):
    y = x[:at(end)]
    n, f, g = len(y), at(fade_out), at(0.002)
    for i in range(f):
        y[n - f + i] *= 1 - (i + 1) / f
    for i in range(g):
        y[i] *= i / g
    return y


def seamless_loop(x, start, end, crossfade):
    """Keep [start, end) and blend the `crossfade` seconds that follow `end` into its start."""
    body = x[at(start):at(end)]
    tail = x[at(end):at(end) + at(crossfade)]
    for i in range(len(tail)):
        t = (i + 0.5) / len(tail)
        body[i] = body[i] * math.sin(t * math.pi / 2) + tail[i] * math.cos(t * math.pi / 2)
    return body


def peak(x, dbfs):
    g = 10 ** (dbfs / 20.0) / max(abs(v) for v in x)
    return [v * g for v in x]


def rms(x, dbfs):
    level = math.sqrt(sum(v * v for v in x) / len(x))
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
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    legit, jm, root = sys.argv[1:]
    staff = lambda n: load_mono_48k(os.path.join(legit, "LEGIT_FIR_Fire_Staff %d-Audio.wav" % n))
    fire = os.path.join(root, "LegitAudioFireStaff")
    save(os.path.join(fire, "FireballFlames.wav"), rms(seamless_loop(staff(22), 3.0, 7.0, 0.5), -20))
    save(os.path.join(fire, "FireImpactSurface.wav"), peak(oneshot(staff(11), 1.10, 0.25), -1))
    save(os.path.join(fire, "FireImpactTarget.wav"), peak(oneshot(staff(9), 1.45, 0.30), -1))
    save(os.path.join(root, "JulienMatthey", "FireballWhoosh.wav"),
         peak(seamless_loop(load_mono_48k(jm), 0.05, 1.55, 0.3), -3))


if __name__ == "__main__":
    main()
