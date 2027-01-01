# Blender: what it is for here, and how we work with it

Decided 1 January 2027 (R122). Read before anybody poses or draws with it.

## Its place

| Step | Tool | Makes |
|---|---|---|
| 1. Pose | **Blender**, by our own `tools/art/mannequin/` | A grey figure: joints, hands, weapon, camera. Free, exact, repeatable |
| 2. Painting | fal.ai | The large picture in our art style, painted over the grey figure |
| 3. Small figure and its moves | PixelLab and our own tools | What walks and fights |
| 4. Movement, light, effects | Unity and our code | The game |

Nothing that Blender draws goes into the app. Our style comes from step 2 and `docs/ART_NORTH_STAR.md`, so a grey figure is never judged for beauty of its surface, only for pose, body, silhouette and camera.

## What others found

- A simple grey model is enough, face and hair are painted later ([illustrator's workflow](https://creativebloq.com/art/digital-art/how-simple-3d-blockouts-help-build-realistic-fantasy-art)). A posed doll is a guide that still has to be corrected with good anatomy ([Clip Studio](https://tips.clip-studio.com/en-us/articles/7038)).
- Dead Cells made its pixel heroes from very plain 3D models, drawn tiny without smoothing, strong poses first and nothing in between, the force coming from effects. They admit flickering points and little detail ([the artist](https://www.gamedeveloper.com/production/art-design-deep-dive-using-a-3d-pipeline-for-2d-animation-in-i-dead-cells-i-)).
- Guilty Gear Xrd: key poses only, the face lit by hand, everything that smells of 3D removed ([report of the talk, Japanese](https://game.watch.impress.co.jp/docs/news/20150307_691725.html)).
- Agents miss small visual differences and are far worse than people at fine shapes. With little to spend, several variants beat a cleverer checker ([BlenderGym](https://arxiv.org/html/2504.01786v1), about half of it read, the rest in summary). A loop of change, render and look beat one try by 35% ([VIGA](https://arxiv.org/abs/2601.11109), abstract only).
- A fuller render as guide kept the shape of hands better than a thin one: overlap 94 against 76 of 100 ([HandVista](https://arxiv.org/html/2612.46295), photographs of hands). **Nobody was found who tested drawn or anime pictures, sleeves or crossed arms.** Our own trials have to show that.

## How we work

1. **Numbers, then eyes.** A pose is a file of numbers and passes `check` first. Change one thing at a time.
2. **Three or four variants**, small and quick, side by side. The best goes on. At most three rounds, then somebody else looks.
3. **Every variant from the camera of the card and from one side view**, with enlarged cuts of both hands, both elbows, both eyes, and as a black shape 120 pixels high.
4. **Who posed it does not judge it.** A fresh judge names, for each arm and leg, where the joint lies and whether the lengths are believable.
5. **What the painter copies must be visible.** Elbow and wrist of each arm lie apart in the picture, cuffs narrow enough to leave the forearm to be read. Kaeda's Super Arts was refused twice because the grey figure hid a forearm behind its cuff. This becomes a number in `check`.
6. **Plain and clean.** No skin detail, no texture. Light comes from the side from which the painting is lit.
7. **Commands are looked up** in the official manual of the pinned version, not remembered.
8. Only the official package with its pinned checksum, in the cloud machine, in a process of its own. No add-ons, no Blender connectors or skills made by others, no bought or free models without a line in `docs/BORROWED.md`.

## Later, as a trial and not as a plan

Our small figures lack poses for last blows and Arts. One hero, one move: key poses from Blender as the guide for the pixel tool, against the same move without it, two blind judges. Only if it wins clearly does it become part of the workflow.
