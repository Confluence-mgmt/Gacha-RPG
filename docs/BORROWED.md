# What came from elsewhere

Rights first, download second, commit last. In our first project 62 sounds had to be taken back: an archive had marked them
as free, but the people who made them never had. They were public by then.

1. Read the licence on **the maker's own page**. A mark set by an uploader, an archive or a list is not enough.
2. Copy the sentence that allows our use (not more than that sentence), and the address of the page, into the table.
3. Check that it allows this use: selling, changing, putting the file itself in a public repo, use by AI tools.
   Those are four different questions.
4. Only then download, and only then commit. No clear licence means no.
5. Buying, and accepting terms, is the person's step. Bought files stay in `artifacts/`, which git ignores.
6. Learn from other products, never take their names, characters, pictures, text or code.

| What | Where in the project | Maker and page | Licence, the sentence that allows it | Checked on, by |
|---|---|---|---|---|
| gitleaks 8.30.1 (program, fetched at check time, not in the repo) | `tools/hygiene/hygiene.py` | Zachary Rice, https://github.com/gitleaks/gitleaks/blob/v8.30.1/LICENSE | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction" | 2026-12-25, T-001 worker |
| Newtonsoft.Json 13.0.2 (NuGet package, not copied in) | `shared/Game.Strings`, `shared/Game.Config`, and 13.0.3 in `tools/validator` | James Newton-King, https://github.com/JamesNK/Newtonsoft.Json/blob/master/LICENSE.md | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction" | 2026-12-25, T-005 worker |
| NJsonSchema 11.6.2 (NuGet, not copied in) | `tools/validator` | Rico Suter, https://github.com/RicoSuter/NJsonSchema | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software" | 2026-12-25, T-002 worker |
| MasterMemory 4.0.0 (NuGet, not copied in) | `shared/Game.Config` | Cysharp, https://github.com/Cysharp/MasterMemory | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software" | 2026-12-25, T-002 worker |
| DbUp (dbup-postgresql 7.0.1, dbup-core 6.1.1) (NuGet, not copied in) | `server/Game.Server` | DbUp contributors, https://github.com/DbUp/dbup-postgresql | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software [...] to deal in the Software without restriction" | 2026-12-25, T-004 worker |
| MagicOnion 7.12.0 (NuGet, not copied in) | `server/`, `shared/Game.Contracts` | Cysharp, https://github.com/Cysharp/MagicOnion | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software [...] to deal in the Software without restriction" | 2026-12-25, T-004 worker |
| Npgsql 11.0.0 (NuGet, not copied in) | `server/Game.Server` | Npgsql, https://github.com/npgsql/npgsql | PostgreSQL licence: "Permission to use, copy, modify, and distribute this software and its documentation for any purpose, without fee, and without a written agreement is hereby granted" | 2026-12-25, T-004 worker |
| PCG32 algorithm and test values, rewritten in C# | `sim/Game.Sim/Core/Pcg32.cs`, `sim/Game.Sim.Tests/Core/RngTests.cs` | Melissa O'Neill, https://www.pcg-random.org, https://github.com/imneme/pcg-c-basic | Apache-2.0: "Licensed under the Apache License, Version 2.0" | 2026-12-25, T-003 worker |
| BannedApiAnalyzers 4.14.0 (NuGet, build only) | `Directory.Packages.props` | Microsoft, https://www.nuget.org/packages/Microsoft.CodeAnalysis.BannedApiAnalyzers | MIT (licence field of the package) | 2026-12-25, T-003 worker |
| rectpack 0.2.2 (installed at run time, tool only) | `tools/art/post/requirements.txt` | secnot, https://github.com/secnot/rectpack/blob/master/LICENSE | Apache-2.0: "a perpetual, worldwide, non-exclusive, no-charge, royalty-free, irrevocable copyright license to reproduce, prepare Derivative Works of [...] and distribute the Work" | 2026-12-25, T-027 worker |
| opencv-python-headless 5.1.0.95 (installed at run time, tool only) | `tools/art/post/`, `tools/art/jobs/` | OpenCV, https://github.com/opencv/opencv-python#licensing | "available under MIT license. OpenCV itself is available under Apache 2" and "All wheels ship with FFmpeg licensed under the LGPLv2.1". Not shipped in the game | 2026-12-25, T-027 worker |
| Pillow 13.0.0 (installed at run time, tool only) | `tools/art/post/`, `tools/art/jobs/`, `tools/ui/` | https://github.com/python-pillow/Pillow/blob/main/LICENSE | MIT-CMU: "Permission to use, copy, modify and distribute this software and its documentation for any purpose and without fee is hereby granted" | 2026-12-25, T-027 worker |
| NumPy 2.5.5 (installed at run time, tool only) | `tools/art/post/`, `tools/art/jobs/`, `tools/ui/` | https://github.com/numpy/numpy/blob/main/LICENSE.txt | BSD-3: "Redistribution and use in source and binary forms, with or without modification, are permitted" | 2026-12-25, T-027 worker |
| setuptools 84.2.1 (builds rectpack, tool only) | `tools/art/post/requirements.txt` | https://github.com/pypa/setuptools/blob/main/LICENSE | MIT: "Permission is hereby granted, free of charge, to any person obtaining a copy of this software" | 2026-12-25, T-027 worker |
| SplitMix64, rewritten in C# | `sim/Game.Sim/Core/RngStreams.cs` | Sebastiano Vigna, https://prng.di.unimi.it/splitmix.c | Public domain: "the author has dedicated all copyright and related and neighboring rights to this software to the public domain worldwide" | 2026-12-25, orchestrator |
| Microsoft.CodeAnalysis.CSharp 4.14.0 (NuGet, build only) | `Directory.Packages.props` | Microsoft, https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp | MIT (licence field of the package) | 2026-12-25, orchestrator |
| fal.ai HTTP documentation, model schemas and price sentences: read, price sentences quoted to compare | `tools/art/jobs/artjobs/provider.py`, `models.json`, `settings.json` | fal.ai, https://fal.ai/docs/api-reference/inference-api/index.md | No licence sentence looked up. Facts only, no code copied | 2026-12-25, worker T-036 |
