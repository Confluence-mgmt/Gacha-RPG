# Agent Sprite Forge, the part we use

Copied unchanged from https://github.com/0x0funky/agent-sprite-forge (MIT, see `LICENSE`). The commit and the sha256 of
every file are in `SOURCE.json`, and a test compares them. **Do not edit these files.** Our own code is in
`tools/art/jobs/`, which calls them.

What is here: the part that sends one request to a picture or video service, waits, downloads the result, and keeps a
ledger of the money. Everything else of the Forge (cut-out, loops, export) is left out: `tools/art/post/` does that work.

To take a newer version: read its LICENSE again, copy the same files, write `SOURCE.json` anew, run the tests.
