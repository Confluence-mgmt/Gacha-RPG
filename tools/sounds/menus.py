"""Ninety seconds of the menus as they sound, for film.sh: the title, home, a page, a reward, three chests, growing, and the portal. python3 menus.py <folder of film.sh>"""
import pathlib, sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import numpy as np
from studio import RATE, decode, pitched, write

GAME = pathlib.Path(__file__).resolve().parents[2] / "client/Assets/Game"
UNDER = .55  # MusicMix.Under
MUSIC = [(0, "title", 14), (14, "home", 54), (68, "summon", 22)]
STEPS = [(4, "tap"), (4.05, "open"), (8, "tap"), (11, "tap"), (14, "page"), (17, "tap"), (17.1, "page"), (19, "page"), (21, "tap"), (21.1, "open"), (23, "back"), (24.5, "refused"), (26, "back"), (28, "claim"), (28.6, "coin"),
         *[(28.66 + i * .066, "count") for i in range(12)], (31, "claim"), (31.6, "coin"), (34, "page"), (36, "chest"), (36.09, "chest"), (36.18, "chest"), (37.4, "chest_open"), (40, "tap"), (40.1, "page"), (42, "tap"),
         (43, "grow"), (43.8, "flash"), (44.5, "grow_word"), (46.2, "level_up"), (47.1, "level_up", 9 / 8), (48, "level_up", 5 / 4), *[(50 + i * .26, "tap") for i in range(8)], (54, "page"), (56, "page"), (58, "open"), (60, "back"),
         (62, "claim"), (62.6, "coin"), (65, "tap"), (68, "page"), (72, "tap"), (73, "portal"), (77, "portal_short"), (79.5, "portal_short"), (82, "portal_short"), (86, "back")]
ROOM = {"claim": (4, .3, .7), "chest_open": (4, .3, .7), "grow_word": (4, .3, .7), "level_up": (4, .3, .7), "portal_short": (4, .3, .7), "portal": (10, .9, 1.2)}


def main(out):
    both, music = np.zeros((90 * RATE, 2)), np.zeros((90 * RATE, 2))
    down = np.zeros(90 * RATE)
    for at, name, lasts in MUSIC:
        x = decode(out / "music" / f"{name}.wav")[:lasts * RATE]
        fade = RATE
        x[:fade] *= np.linspace(0, 1, fade)[:, None]
        x[-fade:] *= np.linspace(1, 0, fade)[:, None]
        music[at * RATE:at * RATE + len(x)] += x * UNDER
    turn = {}
    for at, name, *pitch in STEPS:
        files = sorted((GAME / "Impact/Resources/Blows").glob(f"{name}_[0-9].wav")) or sorted(p for p in (GAME / "Sound/Resources/Cues").glob(f"{name}*.wav") if p.stem == name or p.stem[len(name) + 1:].isdigit())
        turn[name] = (turn.get(name, -1) + 1) % len(files)
        x = decode(files[turn[name]])
        if b"fmt " in files[turn[name]].read_bytes()[:16] and files[turn[name]].read_bytes()[22] == 1: x = x * 2 ** .5  # ffmpeg halves the power of one channel, Unity does not
        x = pitched(x, pitch[0]) if pitch else x
        i = int(at * RATE)
        both[i:i + len(x)] += x[:len(both) - i]
        if name in ROOM:
            deep, holds, back = ROOM[name]
            t = np.arange(int((holds + back) * RATE)) / RATE
            to = np.where(t < holds, np.minimum(1, t / .015), 1 - (t - holds) / back) * deep
            down[i:i + len(to)] = np.maximum(down[i:i + len(to)], to[:len(down) - i])
    write(out / "menus.wav", np.clip(both + music * (10 ** (-down / 20))[:, None], -.89, .89), True)


main(pathlib.Path(sys.argv[1]).resolve())
