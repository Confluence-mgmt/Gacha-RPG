# Six faces for the headings

All from the official repository of Google Fonts, `github.com/google/fonts`, folder `ofl/<name>`, looked up on 2026-12-25 by the
T-039 worker. Each folder holds an `OFL.txt`: "This Font Software is licensed under the SIL Open Font License, Version 1.1." It allows
use in a game that is sold, changes, and the file itself in a public repository: "Permission is hereby granted, free of charge, to any
person obtaining a copy of the Font Software, to use, study, copy, merge, embed, modify, redistribute, and sell modified and unmodified
copies of the Font Software". Three conditions: never sell the font by itself, keep the licence text with it, and give a changed
version another name when the maker reserved the name. The texts lie beside the files, in `client/Assets/Art/StyleLab/Fonts`.

| Face | Maker | Reserved name | What it looks like | Used in |
|---|---|---|---|---|
| Grenze Gotisch | Omnibus-Type, github.com/Omnibus-Type/Grenze-Gotisch | no | broken strokes of old print, cut like metal, wide enough to read | **A** |
| Almendra | Ana Sanfelippo | yes | written with a broad pen, small thorns, as on an old map | **B** |
| Galindo | Brian J. Bonislawsky, Astigmatic | yes | round, fat, a hand-painted fair sign | **C** |
| Germania One | John Vargas Beltrán | yes | a calm, narrow relative of old print, the easiest to read of the first kind | second for A |
| Rakkas | Zeynep Akay | no | heavy poster letters with soft corners | second for B |
| Skranji | Font Diner | yes | rough, carved in wood | second for C |

None of them is Cinzel, Inter, Roboto or Poppins. All ten files have every sign that the screens need: letters, numbers, `, . + / %`
and ä ö ü ß é ñ ç (read out with fontTools).

Changed by us: Grenze Gotisch comes as one file with a movable weight. We took weight 800 out of it with fontTools 4 (`varLib.instancer`),
because Unity shows only the first weight of such a file. Its makers reserved no name. All others are unchanged.

For everything that is not a heading: **Barlow Semi Condensed** (Jeremy Tribby, github.com/jpt/barlow, no reserved name) in A and B,
**Saira Condensed** (Omnibus-Type, reserved name) in C. Both are narrow, with numbers of one width.

To see each face in both screens: `node docs/style/draw/draw.mjs fonts <folder>`.
