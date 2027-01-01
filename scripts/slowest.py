"""Prints which test classes took longest, from the .trx file of a test run, and which tests, so that a part of the check is cut by numbers (T-151)."""
import collections, html, re, sys


def give_up(kind, fault, trace):
    """The run has its result already, and this list is only for reading: whatever is wrong with it is said in one line."""
    print(f"no timing list: {kind.__name__}: {fault}")


sys.excepthook = give_up
text = open(sys.argv[1], encoding="utf-8-sig").read()
owner = dict(re.findall(r'<UnitTest [^>]*?id="([^"]+)".*?<TestMethod [^>]*?className="([^"]+)"', text, re.S))
took, tests = collections.Counter(), []
for result in re.findall(r"<UnitTestResult [^>]*>", text):
    fields = dict(re.findall(r'(\w+)="([^"]*)"', result))
    hours, minutes, seconds = fields.get("duration", "0:0:0").split(":")
    took[owner[fields["testId"]]] += int(hours) * 3600 + int(minutes) * 60 + float(seconds)
    tests.append((int(hours) * 3600 + int(minutes) * 60 + float(seconds), owner[fields["testId"]].split(".")[-1] + "." + re.sub(r"^[\w.]*\.(?=\w+(\(|$))", "", html.unescape(fields.get("testName", "")))))
if not took: raise ValueError("no test in the file")
print(f"slowest test classes, of {len(took)} (seconds, side by side ones added up):")
for name, seconds in took.most_common(int(sys.argv[2]) if len(sys.argv) > 2 else 12):
    print(f"  {seconds:6.1f}  {name}")
if len(sys.argv) > 2 and int(sys.argv[2]) > 10:  # on GitHub
    print("slowest single tests:")
    for seconds, name in sorted(tests, reverse=True)[:10]: print(f"  {seconds:6.1f}  {name}")
