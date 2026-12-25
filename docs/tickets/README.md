# Ticket index

One line per ticket. Only the orchestrator changes it. Workers read their own ticket, not this file.
States: `todo`, `in flight`, `review`, `approved <commit>`, `merged`, `parked`.
`scripts/lint_project.py` checks that the index and the files agree and that no two tickets that can run together own the same file.

| Ticket | Name | Lane | Blocked by | State |
|---|---|---|---|---|
| T-001 | Format and secret scan | parallel | none | in flight |
| T-002 | Config: schemas, loader, validator | parallel | none | review |
| T-003 | Sim core: ticks, random, hash | parallel | none | in flight |
| T-004 | Server: login and safe requests | parallel | none | in flight |
| T-005 | Strings: names and text | parallel | none | approved 4ed4ba156f20e2bb4289ba3c23e6a827e813ebd4 |
| T-006 | Unity project and four scenes | serial | T-003, T-004 | todo |
| T-007 | Boot: log in and show a server value | serial | T-005, T-006 | todo |
| T-008 | Phone builds: TestFlight and Android | serial | T-007 | todo |
| T-009 | Server on AWS | serial | T-004 | in flight |
| T-010 | Agent test A: build info panel | parallel | T-007 | todo |
| T-011 | Agent test B: comfort settings | parallel | T-007 | todo |
| T-012 | Movement and reach | parallel | T-002, T-003 | todo |
| T-013 | Damage, critical and elements | parallel | T-002, T-003 | todo |
| T-014 | Gauge and yellow orbs | parallel | T-002, T-003 | todo |
| T-015 | Break and the boss gauge | parallel | T-002, T-003 | todo |
| T-016 | Status effects, buffs, barriers | parallel | T-002, T-003 | todo |
| T-017 | Auto play rules | parallel | T-002, T-003 | todo |
| T-018 | The whole battle | serial | T-012, T-013, T-014, T-015, T-016, T-017 | todo |
| T-019 | First fight content and balance bot | serial | T-018 | todo |
| T-020 | Battle on screen, placeholder shapes | serial | T-007, T-019 | todo |
| T-021 | Battle controls and overlay | serial | T-020 | todo |
| T-022 | Server checks every battle | serial | T-009, T-018, T-020 | todo |
| T-023 | Impact: pause, shake, flash, cut-in, sound | serial | T-021 | todo |
| T-024 | Playtest build | serial | T-008, T-022, T-023 | todo |
| T-025 | Style guide with three directions | parallel | none | in flight |
| T-026 | Art tools: clips from approved stills | parallel | none | in flight |
| T-027 | Art tools: cut out, check, pack | parallel | none | in flight |
| T-028 | Frame player and ArtLab | parallel | T-007, T-027 | todo |
| T-029 | Effects kit for five elements | parallel | T-028, T-023 | todo |
| T-030 | Master character: Kaeda, still | serial | T-025, T-026 | todo |
| T-031 | Master character: Kaeda, all actions | serial | T-030, T-028 | todo |
| T-032 | Second unit: Maren | parallel | T-031 | todo |
| T-033 | Fire Giant Boss art | parallel | T-031 | todo |
| T-034 | Art gate: real art in the real fight | serial | T-024, T-029, T-032, T-033 | todo |
