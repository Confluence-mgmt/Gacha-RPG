#!/usr/bin/env python3
"""What did each agent use? Read from Claude Code's own files on this machine (T-256). Says numbers and ids, never a word of a conversation.

  scripts/usage.py                    every conversation of this machine, the one that used most first
  scripts/usage.py <folder or file>   only these
  --pause <minutes>  from when a pause counts as long (5)      --top <n>  so many lines (40)

calls      answers of the model
read       tokens that came out of the prompt cache: cheap
written    tokens put into the cache
again      of these, what had been in the last call already and was written once more after a long pause: waste
other      of these, what was written once more without a pause: something at the beginning of the conversation had changed
output     tokens the model wrote
largest    the largest context of one call
Places: a subagent's file is ~/.claude/projects/<project>/<conversation>/subagents/agent-<id>.jsonl, a conversation's own file lies beside that folder.
"""
import argparse, datetime, json, sys
from pathlib import Path

FIELDS = ("calls", "read", "written", "again", "other", "output", "largest")


def calls(file):
    """One entry for each answer: an answer is written down in several lines with the same id, and the last one has the final numbers."""
    found = {}
    with open(file, encoding="utf-8", errors="replace") as lines:
        for line in lines:
            if '"usage"' not in line: continue
            try:
                entry = json.loads(line)
                message, when = entry["message"], datetime.datetime.fromisoformat(entry["timestamp"].replace("Z", "+00:00"))
                usage = message["usage"]
                if entry["type"] != "assistant": continue
                fresh, written, read, output = (int(usage.get(name) or 0) for name in
                    ("input_tokens", "cache_creation_input_tokens", "cache_read_input_tokens", "output_tokens"))
            except (ValueError, KeyError, TypeError, AttributeError): continue  # half a line, or one of another kind
            if not fresh + written + read + output: continue  # made by the program itself, not by the model
            begin = found.get(message.get("id"), {}).get("when", when)
            found[message.get("id")] = {"when": begin, "end": when, "fresh": fresh, "written": written, "read": read, "output": output}
    return sorted(found.values(), key=lambda one: one["when"])


def add_up(file, pause):
    total, before = dict.fromkeys(FIELDS, 0), None
    for one in calls(file):
        context = one["fresh"] + one["written"] + one["read"]
        total["calls"] += 1
        for name in ("read", "written", "output"): total[name] += one[name]
        total["largest"] = max(total["largest"], context)
        if before:
            # What was there in the last call and did not come out of the cache now. Never more than was written.
            twice = min(one["written"], max(0, min(before["context"], context) - one["read"]))
            long = (one["when"] - before["end"]).total_seconds() > pause * 60
            total["again" if long else "other"] += twice
        before = {"context": context, "end": one["end"]}
    return total


def name_of(file):
    """Ids only: a title or a first question would be a word of the conversation."""
    return file.stem if file.stem.startswith("agent-") else "chat-" + file.stem[:8]


def main():
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("places", nargs="*", type=Path)
    ask.add_argument("--pause", type=float, default=5)
    ask.add_argument("--top", type=int, default=40)
    asked = ask.parse_args()
    files = {file for place in asked.places or [Path.home() / ".claude/projects"] for file in ([place] if place.is_file() else place.rglob("*.jsonl"))}
    rows = [(name_of(file), add_up(file, asked.pause)) for file in sorted(files)]
    rows = sorted((row for row in rows if row[1]["calls"]), key=lambda row: -row[1]["written"])
    if not rows: sys.exit("usage: no conversation found there")
    every = {name: (max if name == "largest" else sum)(row[name] for _, row in rows) for name in FIELDS}
    print(f"{'agent':<26}" + "".join(f"{name:>13}" for name in FIELDS))
    for name, row in [*rows[:asked.top], (f"all {len(rows)}", every)]:
        print(f"{name[:26]:<26}" + "".join(f"{row[field]:>13,}" for field in FIELDS))
    if len(rows) > asked.top: print(f"({len(rows) - asked.top} more, see --top)")


if __name__ == "__main__":
    main()
