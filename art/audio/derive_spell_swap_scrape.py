"""Derive the spell swap scrape from a CC0 metal friction recording picked by ear.

Pure Python (standard library only), deterministic:

    python -I art/audio/derive_spell_swap_scrape.py <sliding-metal-scrapes-wav> <output-wav>

Source: "SSE Library: METAL" (USC Cinema / Sunset Editorial Collection), CC0 1.0
(https://archive.org/details/SSE_Library_METAL), FRICTION/"METLFric_Sliding metal scrapes_CS_USC.wav":
24-bit 48 kHz mono, nine separate scrapes of metal on metal. The source is not stored in the repo.

Output (16-bit mono 48 kHz), normally game/Assets/ThirdParty/InternetArchive/SSELibraryMetal/SpellSwapScrape.wav:
    the first stroke of the fourth scrape (18.56-19.06 s; the second stroke starts near 19.10 s), played back
    three times faster by linear-interpolation resampling (+19 semitones, 0.17 s), so it reads as a short, bright
    blade-on-blade friction; 4 ms fade-in, 50 ms linear fade-out, peak -3 dBFS. The in-game level is set by the
    WizardSfxLibrary volume and the player's effects level.
"""

import math
import struct
import sys
import wave

START_SECONDS = 18.56
END_SECONDS = 19.06
SPEED = 3.0
FADE_IN_SECONDS = 0.004
FADE_OUT_SECONDS = 0.05
PEAK = 10 ** (-3 / 20.0)


def read_segment(path):
    with wave.open(path, "rb") as wav:
        if wav.getnchannels() != 1 or wav.getsampwidth() != 3 or wav.getframerate() != 48000:
            raise SystemExit("Expected the 24-bit mono 48 kHz SSE source.")
        rate = wav.getframerate()
        wav.setpos(int(START_SECONDS * rate))
        raw = wav.readframes(int((END_SECONDS - START_SECONDS) * rate))
    samples = [int.from_bytes(raw[i:i + 3], "little", signed=True) / 8388608.0 for i in range(0, len(raw), 3)]
    return rate, samples


def speed_up(samples, speed):
    out, pos = [], 0.0
    while pos < len(samples) - 1:
        i = int(pos)
        frac = pos - i
        out.append(samples[i] * (1 - frac) + samples[i + 1] * frac)
        pos += speed
    return out


def fade(samples, rate):
    count = len(samples)
    fade_in, fade_out = int(FADE_IN_SECONDS * rate), int(FADE_OUT_SECONDS * rate)
    return [s * min(1.0, i / fade_in, (count - i) / fade_out) for i, s in enumerate(samples)]


def main():
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    rate, samples = read_segment(sys.argv[1])
    samples = fade(speed_up(samples, SPEED), rate)
    gain = PEAK / max(abs(s) for s in samples)
    with wave.open(sys.argv[2], "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(rate)
        out.writeframes(struct.pack("<%dh" % len(samples), *[int(s * gain * 32767) for s in samples]))
    rms = math.sqrt(sum((s * gain) ** 2 for s in samples) / len(samples))
    print("%s: %.3f s, peak -3.0 dBFS, RMS %.1f dBFS" % (sys.argv[2], len(samples) / rate, 20 * math.log10(rms)))


if __name__ == "__main__":
    main()
