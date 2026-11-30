"""Generate the short, synthetic hiss shipped with Maodie Desktop."""

import math
import random
import struct
import wave
from pathlib import Path


def write_hiss(path: Path) -> None:
    rate = 22050
    signal = random.Random(250)
    duration = 0.27
    low = 0.0
    smooth = 0.0
    sample_bytes = bytearray()

    for index in range(round(rate * duration)):
        time = index / rate
        noise = signal.uniform(-1.0, 1.0)
        low += 0.20 * (noise - low)
        smooth += 0.57 * ((noise - low) - smooth)
        attack = min(1.0, time / 0.009)
        tail = (1.0 - time / duration) ** 1.7
        pulse = 0.92 + 0.08 * math.sin(2.0 * math.pi * 28 * time)
        sample = struct.pack("<h", round(smooth * attack * tail * pulse * 15600))
        sample_bytes.extend(sample)

    with wave.open(str(path), "wb") as audio:
        audio.setnchannels(1)
        audio.setsampwidth(2)
        audio.setframerate(rate)
        audio.writeframes(sample_bytes)


if __name__ == "__main__":
    write_hiss(Path(__file__).resolve().parents[1] / "assets" / "hiss.wav")
