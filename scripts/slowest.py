"""Prints which test classes took longest, from the .trx file of a test run, so that a part of the check is cut by numbers (T-151)."""
import collections, re, sys

text = open(sys.argv[1], encoding="utf-8-sig").read()
owner = dict(re.findall(r'<UnitTest [^>]*?id="([^"]+)".*?<TestMethod [^>]*?className="([^"]+)"', text, re.S))
took = collections.Counter()
for result in re.findall(r"<UnitTestResult [^>]*>", text):
    fields = dict(re.findall(r'(\w+)="([^"]*)"', result))
    hours, minutes, seconds = fields.get("duration", "0:0:0").split(":")
    took[owner[fields["testId"]]] += int(hours) * 3600 + int(minutes) * 60 + float(seconds)
print(f"slowest test classes, of {len(took)} (seconds, side by side ones added up):")
for name, seconds in took.most_common(int(sys.argv[2]) if len(sys.argv) > 2 else 12):
    print(f"  {seconds:6.1f}  {name}")
