"""What each agent used, and the settings that keep it low (T-256)."""
import json, re, subprocess, sys, tempfile, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def answer(id, at, read=0, written=0, output=0, fresh=0, kind="assistant", **more):
    return json.dumps({"type": kind, "timestamp": f"2027-01-01T{at}Z", "sessionId": "PRIVATE", "slug": "PRIVATE-name", "message": {
        "id": id, "content": [{"type": "text", "text": "PRIVATE words"}],
        "usage": {"input_tokens": fresh, "cache_read_input_tokens": read, "cache_creation_input_tokens": written, "output_tokens": output}}, **more})


class UsageTests(unittest.TestCase):
    def use(self, files, *args):
        with tempfile.TemporaryDirectory() as temp:
            for name, lines in files.items():
                file = Path(temp) / name
                file.parent.mkdir(parents=True, exist_ok=True)
                file.write_text("\n".join(lines), encoding="utf-8")
            run = subprocess.run([sys.executable, "-I", ROOT / "scripts/usage.py", temp, *args], capture_output=True, text=True)
            return run.returncode, run.stdout + run.stderr

    def row(self, lines, *args):
        code, said = self.use({"one/subagents/agent-a1.jsonl": lines}, *args)
        self.assertEqual(0, code, said)
        return [int(one.replace(",", "")) for one in re.search(r"(?m)^agent-a1 +(.*)", said).group(1).split()]

    #                              calls    read written  again other output largest
    def test_a_pause_that_loses_the_cache_is_seen(self):
        lines = [answer("a", "10:00:00", written=1000, output=5), answer("b", "10:01:00", read=1000, written=200, output=5),
                 answer("c", "10:20:00", written=1500, output=5)]  # 1,200 of them were there before
        self.assertEqual([3, 1000, 2700, 1200, 0, 15, 1500], self.row(lines))

    def test_a_pause_that_keeps_the_cache_costs_nothing(self):
        self.assertEqual([2, 1000, 1100, 0, 0, 0, 1100], self.row([answer("a", "10:00:00", written=1000), answer("b", "10:50:00", read=1000, written=100)]))

    def test_written_again_without_a_pause_is_told_apart(self):
        lines = [answer("a", "10:00:00", written=1000), answer("b", "10:04:00", read=300, written=900)]
        self.assertEqual([2, 300, 1900, 0, 700, 0, 1200], self.row(lines))
        self.assertEqual([2, 300, 1900, 700, 0, 0, 1200], self.row(lines, "--pause", "3"))

    def test_a_conversation_that_was_cut_short_is_not_waste(self):
        """After a summary the context is smaller: only what is still there can have been written twice."""
        self.assertEqual([2, 0, 1300, 300, 0, 0, 1000], self.row([answer("a", "10:00:00", written=1000), answer("b", "11:00:00", written=300)]))

    def test_an_answer_in_several_lines_counts_once(self):
        lines = [answer("a", "10:00:00", written=1000, output=1), answer("a", "10:00:09", written=1000, output=80), answer("b", "10:05:05", read=1000, written=10)]
        self.assertEqual([2, 1000, 1010, 0, 0, 80, 1010], self.row(lines))

    def test_broken_and_foreign_lines_are_passed_over(self):
        good = answer("a", "10:00:00", written=7, fresh=3)
        lines = ["", "{\"usage\"", "[\"usage\"]", "{\"usage\": 1}", answer("u", "10:00:00", written=99, kind="user"), answer("none", "10:01:00"),
                 "{\"type\": \"assistant\", \"timestamp\": 5, \"message\": {\"usage\": {}}}", good, good[:-30]]
        self.assertEqual([1, 0, 7, 0, 0, 0, 10], self.row(lines))

    def test_no_word_of_a_conversation_is_said(self):
        lines = [answer("a", "10:00:00", written=7), "PRIVATE \"usage\" half a line", answer("PRIVATE-id", "bad PRIVATE time", written=1)]
        code, said = self.use({"12345678-PRIVATE-title.jsonl": lines, "x/subagents/agent-b2.jsonl": lines})
        self.assertEqual(0, code, said)
        self.assertNotIn("PRIVATE", said)
        self.assertIn("chat-12345678", said)
        self.assertRegex(said, r"(?m)^all 2 +2 +0 +14 ")

    def test_nothing_there_is_said(self):
        self.assertNotEqual(0, self.use({"a.jsonl": ["{}"]})[0])


class SettingsTests(unittest.TestCase):
    def test_helpers_keep_their_cache_for_an_hour_and_nothing_else_is_set(self):
        """A permission in this file would hold for everybody who opens the project."""
        self.assertEqual({"subagentPromptCacheTtl": "1h"}, json.loads((ROOT / ".claude/settings.json").read_text()))

    def test_only_the_scout_has_a_smaller_model_and_it_can_change_nothing(self):
        heads = {file.stem: file.read_text().split("---")[1] for file in (ROOT / ".claude/agents").glob("*.md")}
        self.assertEqual({"scout"}, {name for name, head in heads.items() if re.search(r"(?m)^model:", head)})
        self.assertRegex(heads["scout"], r"(?m)^model: haiku$")
        self.assertRegex(heads["scout"], r"(?m)^tools: Read, Grep, Glob$")


if __name__ == "__main__":
    unittest.main()
