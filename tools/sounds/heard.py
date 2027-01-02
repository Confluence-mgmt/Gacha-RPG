"""Measures the sounds that were bought for the trial of T-277, beside those of the game. Hearing is the work of a person.

    python3 tools/sounds/heard.py            all. Needs numpy and scipy: the packages of tools/motion/run.sh will do

lufs: its loudest 400 ms. peak: in dB below the most a file can hold. silence: until a tenth of its peak. top: until its peak. rings: what Meter.Rings of the tests says,
bells have .25 to .6, a blow less than .1 (R74). swell: the loudest quarter against the softest. heights: how many, a beep has few.
"""
import json, pathlib, subprocess, sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
from studio import RATE, decode, loudest, whole

ROOT = pathlib.Path(__file__).resolve().parents[2]
BOUGHT = ROOT / "art-src/units/sounds/sound"
NOW = {"arts_light": "Impact/Resources/Blows/arts_light_*.wav", "rise_light": "Impact/Resources/Blows/rise_light_1.wav", "hit_steel": "Impact/Resources/Blows/hit_steel_*.wav"}


def sound(path):
    """As Unity plays it: one channel as it is in both ears. ffmpeg would halve its power."""
    one = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=channels", "-of", "csv=p=0", str(path)], capture_output=True, text=True, check=True).stdout.strip() == "1"
    return decode(path) * (2 ** .5 if one else 1)


def rings(x):
    """As Meter.Rings: what is left above 600 Hz a moment after the blow, and how much of that lies on eight thin lines."""
    size = 2 ** int(np.ceil(np.log2(len(x))))
    f = np.fft.rfft(x, size)
    f[np.fft.rfftfreq(size, 1 / RATE) < 600] = 0
    high = np.fft.irfft(f, size)[:len(x)]
    sums, n = np.r_[0, np.cumsum(high ** 2)], RATE // 20
    at = int(np.argmax(sums[n:] - sums[:-n])) + RATE * 6 // 100
    if at >= len(high) or sums[-1] <= 0: return 0.
    window = 16_384
    part = np.zeros(window)
    some = high[at:at + window]
    part[:len(some)] = some
    power = np.abs(np.fft.rfft(part * np.hanning(window))) ** 2
    whole_, lines = power.sum(), 0
    for _ in range(8):
        top = int(power.argmax())
        near = slice(max(0, top - 4), top + 5)
        lines += power[near].sum()
        power[near] = 0
    return float(lines / whole_ * (sums[min(len(high), at + window)] - sums[at]) / sums[-1]) if whole_ > 0 else 0.


def measure(x):
    one, loud = x.mean(1), np.abs(x).max(1)
    peak = loud.max()
    quarters = [np.sqrt((q ** 2).mean()) for q in np.array_split(one, 4)]
    return {"seconds": round(len(x) / RATE, 2), "lufs": round(float(loudest(x)), 1), "peak": round(20 * np.log10(peak), 1), "silence_ms": round(float(np.argmax(loud > .1 * peak)) / RATE * 1000, 1),
            "top_ms": round(float(loud.argmax()) / RATE * 1000), "rings": round(rings(one), 3), "swell": round(float(max(quarters) / max(min(quarters), 1e-9)), 1)}


def main():
    for cue, files in NOW.items():
        for file in sorted((ROOT / "client/Assets/Game").glob(files)): print(f"{file.stem:28}", json.dumps(measure(sound(file))))
    for file in sorted(BOUGHT.glob("*/*/generated.wav")):
        x = sound(file)
        print(f"{file.parent.relative_to(BOUGHT).as_posix():28}", json.dumps({**measure(x), **({"lufs_whole": round(whole(x), 1)} if len(x) > 10 * RATE else {})}))


if __name__ == "__main__": main()
