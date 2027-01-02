#!/usr/bin/env bash
# One thing that a player does, in the run that "play.sh <folder> --by-hand" holds open. Gives back a picture of what is there then. Places are in points of the picture, from its top left.
#   hand.sh look | tap X Y | hold X Y MILLISECONDS | swipe X1 Y1 X2 Y2 MILLISECONDS | drag X1 Y1 X2 Y2 REST MILLISECONDS | two X1 Y1 X2 Y2 LATER | wait MILLISECONDS | end
exec python3 -I - "$@" <<'P'
import json, socket, sys
with socket.socket(socket.AF_UNIX) as line:
    try: line.connect("/tmp/gacha-rpg-robot/hand")
    except OSError: sys.exit("hand: no run is open. Start one: tools/robot/play.sh <folder of game-linux> --by-hand")
    with line.makefile("rw", encoding="utf-8") as talk:
        talk.write(" ".join(sys.argv[1:]) + "\n"); talk.flush()
        answer = json.loads(talk.readline() or '{"refused": "the run has ended"}')
for word in ("refused", "alarm"):
    if word in answer: print(f"{word.upper()}: {answer[word]}")
if "picture" in answer: print(f"{answer['seconds']} s of the game. Picture: {answer['picture']}")
sys.exit("refused" in answer)
P
