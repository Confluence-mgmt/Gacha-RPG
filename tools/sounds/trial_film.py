"""The listening film of T-277: each bought sound beside ours, alone and in the same piece of our own first fight. The app is not touched: the fight is mixed in a copy of the project.

    trial_film.py <copy of the project> <folder>      needs numpy, scipy, Pillow (tools/motion), ffmpeg, dotnet

Everything is made as loud as ours, cut to its contact and as short as ours, or the louder one would win. A bought layer of the boss music is brought into our key and onto our beat. As loud as in the app.
"""
import os, pathlib, shutil, subprocess, sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from heard import BOUGHT, ROOT, sound
from studio import RATE, cut, decode, ends, level, lay, pitched, round_, whole, write

GAME = "client/Assets/Game"
BLOWS, MUSIC = f"{GAME}/Impact/Resources/Blows", f"{GAME}/Sound/Resources/Music"
# The files of the first fight that take the sound (its Arts are of fire, water and earth), how loud (make.py), the piece of the fight.
CUES = {
    "hit_steel": ("A plain blow", "a sword on armor", [f"hit_steel_{i}" for i in range(1, 7)], -25, (26., 31.)),
    "rise_light": ("Power gathers", "before an Arts of light", ["rise_fire_1", "rise_water_1", "rise_earth_1"], -17, (17., 20.4)),
    "arts_light": ("An Arts of light", "the heaviest blow", [f"arts_{e}_{i}" for e in ("fire", "water", "earth") for i in (1, 2)], -10.6, (19.2, 23.2)),
    "giant_boss_upper": ("Second layer of the boss music", "on top of our track", [], -20, (28., 41.)),
}
WHO = {"now": "now", "mirelo": "Mirelo SFX 2.1", "stable_small": "Stable Audio 3 Small", "stable_medium": "Stable Audio 3 Medium", "lyria": "Lyria 4"}
BEDS = {"mirelo": (.8, 2.9), "stable_small": (0., 2.2)}  # the even part: one swells first, the other falls silent
KEY = {"lyria": 3, "stable_medium": -2}  # half steps to C minor: they came in A minor and D minor
BAR = 4 * 60 / 175


def start(x):
    loud = np.abs(x).max(1)
    return x[max(0, int(np.argmax(loud > .1 * loud.max())) - 48):]


def fitted(cue, who):
    """[the bought sound for each file it takes the place of], or ours."""
    title, _, files, lufs, _ = CUES[cue]
    if who == "now": return [sound(ROOT / BLOWS / f"{cue}_{1 + i % (6 if cue == 'hit_steel' else 1 if cue == 'rise_light' else 2)}.wav") for i in range(len(files))]
    x = sound(BOUGHT / cue / f"{who}-1" / "generated.wav")
    if cue == "rise_light":
        a, b = BEDS[who]
        x = round_(x[int(a * RATE):int(b * RATE)], b - a - .36)
        return [level(x, lufs)] * len(files)
    x = start(x)[:int((.45 if cue == "hit_steel" else 1.9) * RATE)]
    return [level(ends(x, .15 if cue == "hit_steel" else .3), lufs)] * len(files)


def onsets(x, hop=480):
    x = cut(x, 60).mean(1)
    frames = np.lib.stride_tricks.sliding_window_view(x, 1024)[::hop] * np.hanning(1024)
    on = np.maximum(0, np.diff(np.log1p(20 * np.abs(np.fft.rfft(frames))), axis=0)).sum(1)
    return on - np.convolve(on, np.ones(50) / 50, "same")


def layered(who):
    """Our track, and the bought layer in its key, on its beat, as loud as a second layer may be."""
    ours = decode(ROOT / MUSIC / "giant_boss.ogg")
    if who == "now": return ours, None
    up = 2 ** (KEY[who] / 12)
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(BOUGHT / "giant_boss_upper" / f"{who}-1" / "generated.wav"), "-af", f"aresample={RATE},asetrate={RATE * up:.0f},aresample={RATE},atempo={1 / up:.9f}", "-ac", "2", "-ar", str(RATE), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).reshape(-1, 2).astype(float)
    a, b = onsets(ours), onsets(x)
    n = min(len(a), len(b)) - 300
    step = lambda s: float((a[:n] * b[s:s + n]).sum())
    best = max(range(int(BAR * 100) + 1), key=step)
    print(who, "moved by", best * 10, "ms")
    x = x[best * 480:]
    x = np.r_[x, np.zeros((max(0, len(ours) - len(x)), 2))][:len(ours)]
    x = x * 10 ** ((CUES["giant_boss_upper"][3] - whole(x)) / 20)
    return ours + x, x


def fight(copy, folder, cue, who):
    """Our first fight with this sound in it, mixed by the code of the game."""
    out = folder / f"{cue}-{who}"
    if (out / "fight.wav").exists(): return decode(out / "fight.wav")
    music = folder / "music"
    for file in (ROOT / BLOWS).glob("*.wav"): shutil.copyfile(file, copy / BLOWS / file.name)
    for name, x in zip(CUES[cue][2], fitted(cue, who) if CUES[cue][2] else []): write(copy / BLOWS / f"{name}.wav", x, name.startswith("arts"))
    shutil.rmtree(music, ignore_errors=True)
    music.mkdir(parents=True)
    for file in (ROOT / MUSIC).glob("*.ogg"): write(music / f"{file.stem}.wav", decode(file), True)
    if cue == "giant_boss_upper":
        write(music / "giant_boss.wav", layered(who)[0], True)  # the first fight is one against a giant
    subprocess.run(["dotnet", "test", str(copy / "client/Dotnet/Tests"), "--nologo", "--no-build", "-v", "q", "--filter", "FullyQualifiedName~FightMixTests.TheFightGoesToItsEnd"], check=True, capture_output=True,
                   env={**os.environ, "SOUND_MUSIC": str(music), "SOUND_OUT": str(out)})
    return decode(out / "fight.wav")


def soft(x, seconds=.12):
    n = int(seconds * RATE)
    x = x.copy()
    x[:n // 4] *= np.linspace(0, 1, n // 4)[:, None]
    x[-n:] *= np.linspace(1, 0, n)[:, None]
    return x


def card(title, under, names, at, what, wave=None):
    font = lambda s, bold=True: ImageFont.truetype(f"/usr/share/fonts/truetype/dejavu/DejaVuSans{'-Bold' if bold else ''}.ttf", s)
    img = Image.new("RGB", (1280, 720), (24, 20, 36))
    d = ImageDraw.Draw(img)
    d.text((80, 60), title, font=font(54), fill=(255, 214, 140)); d.text((80, 132), under, font=font(28, False), fill=(190, 180, 205))
    for i, name in enumerate(names):
        on = i == at
        d.rounded_rectangle((80, 220 + 104 * i, 1200, 308 + 104 * i), 16, fill=(226, 142, 54) if on else (44, 38, 60))
        d.text((110, 240 + 104 * i), f"{'1AB'[i] if i else '-'}   {name}", font=font(38, on), fill=(20, 14, 20) if on else (170, 160, 190))
    d.text((80, 548), what, font=font(30, False), fill=(235, 230, 240))
    if wave is not None:
        top = max(np.abs(wave).max(), 1e-6)
        for i, part in enumerate(np.array_split(np.abs(wave).max(1), 1120)): h = 40 * part.max() / top; d.line((80 + i, 650 - h, 80 + i, 650 + h), fill=(120, 104, 160))
    return img


def main(copy, folder):
    folder.mkdir(parents=True, exist_ok=True)
    parts, rows, t = [], [], 0.
    def add(img, x):
        nonlocal t
        name = folder / f"card-{len(rows):02}.png"
        img.save(name); parts.append(x); rows.append((name, len(x) / RATE)); t += len(x) / RATE
    add(card("What to listen for", "Which of the three would you like to hear a hundred times?", [], -1, ""), np.zeros((5 * RATE, 2)))
    for cue, (title, under, _, _, (a, b)) in CUES.items():
        models = [p.name[:-2] for p in sorted((BOUGHT / cue).iterdir())]
        who, names = ["now", *models], [WHO["now"], *(WHO[m] for m in models)]
        if cue == "giant_boss_upper": names[0] = "now: no second layer"
        add(card(title, under, names, -1, "Ours first, then the two bought ones"), np.zeros((int(1.5 * RATE), 2)))
        for i, w in enumerate(who):
            if CUES[cue][2]:
                one = fitted(cue, w)[0]
                if cue == "rise_light": one = np.tile(one, (2, 1))[:int(2 * RATE)]
                one = soft(np.r_[one, np.zeros((int(.35 * RATE), 2))])
                add(card(title, under, names, i, "alone", one), one)
            x = fight(copy, folder, cue, w)[int(a * RATE):int(b * RATE)]
            if w == "now": ours = x
            elif np.array_equal(x, ours): raise SystemExit(f"{cue} of {w} is not heard in the fight")
            x = soft(x, .3)
            add(card(title, under, names, i, "in our fight", x), np.r_[x, np.zeros((int(.25 * RATE), 2))])
    write(folder / "film.wav", np.concatenate(parts), True)
    (folder / "cards.txt").write_text("".join(f"file '{n}'\nduration {s:.4f}\n" for n, s in rows) + f"file '{rows[-1][0]}'\n")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "concat", "-safe", "0", "-i", str(folder / "cards.txt"), "-i", str(folder / "film.wav"), "-vf", "fps=10,format=yuv420p", "-c:v", "libx264", "-crf", "24", "-c:a", "aac", "-b:a", "320k", "-t", f"{t:.3f}", "-movflags", "+faststart", str(folder / "trial.mp4")], check=True)
    print(f"{t:.1f} seconds")


if __name__ == "__main__": main(*(pathlib.Path(p).resolve() for p in sys.argv[1:3]))
