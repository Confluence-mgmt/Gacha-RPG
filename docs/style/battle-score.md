# Battle: score

The looks score of add-on 12.1 waits for T-076, when the final art is there (ruling R58). What stands here now is a plain, exchangeable look
in the places and with the timing of `docs/REFERENCE_TOUR.md`.

## The captures

Pictures of screens are not in the repo (ruling R31). Twelve moments on three kinds of glass, drawn by the real overlay of a real fight.
The pictures and letters of the look are in Git LFS. Fetch them first, or the preview has only small text files that say where they are:

```
git lfs pull --include "client/Assets/Art/UiKit/**"
dotnet test client/Dotnet/Tests --filter FullyQualifiedName~BattleOverlay
node client/Assets/Game/UiKit/Preview~/preview.mjs shots <new folder outside the project>
tools/ui/run.sh check <that folder>/fight-won
```

The figures and the place in them are sample pictures of the kit: Unity draws them, and Unity is not needed here. `-alone` are the pages without
the fight under them, for the check.

| Moment | tools/ui |
|---|---|
| opening, way, won, results, paused | no faults |
| offer | "lines": the preview has no measure for the empty line in the text. Our own drawing only |
| last | a card's word is measured together with the foot of "Break" above it. They do not touch |
| boss, ready, first, drag, read | numbers of hits, names over heads and plates move and may meet for a moment, and a number that fades is faint. An item is dim while another one is dragged. The controls have no fault |

## A new player casts Arts within 60 seconds

| Proof | Result |
|---|---|
| A stand-in who only taps the bright cards once a second and flicks up the card with a word, Auto off, 3 seconds to see it (`OverlayTests.ANewPlayerCanCastArtsWithinAMinute`, 5 fights) | first word after 12 to 15 s, first Arts after 16 to 22 s |
| Somebody who has never seen the game | **open**. Nobody was asked yet. It needs a phone and a person |

A flick up is not explained on the screen: the card rises, a word breaks out of its top and its last ring beats once a second.
Whether a person reads that as "up" is what the open line has to show.

## Score

| Date | Judge | Score | Notes |
|---|---|---|---|
| | | waits for T-076 | |
