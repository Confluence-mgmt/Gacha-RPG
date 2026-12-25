# What must always hold

Each line, if broken, makes the project wrong, not just unfinished. A change that touches a line names it.
The full list is the eight laws in section 2 of the spec.

1. `scripts/check.sh` passes on main at all times.
2. No secret, no file without a clear licence and no Grand Summoners file or image is ever in the project, a prompt or a reference slot. → `scripts/lint_project.py`, `docs/BORROWED.md`
3. Same seed and same inputs give the same battle on every device. → `DeterminismTests` (T-003)
4. The server decides everything of value, and a repeated request id never grants or charges twice. → `RequestIdTests` (T-004)
5. No balance number in code: it lives in `/config` and passes the validator. → `ConfigValidatorTests` (T-002)
6. Nothing by a third party that instructs or steers an agent (skill, plugin, prompt pack, community MCP server) is used. → ruling R24
