#!/usr/bin/env python3
"""Says what kind of licence file this is, in yes and no only, never a value from it."""
import sys
import xml.etree.ElementTree as ET
from datetime import datetime, timezone

try: root = ET.parse(sys.argv[1]).getroot()
except ET.ParseError: sys.exit("licence file: this is no XML, so not the contents of a .ulf file")
tags = {e.tag.split("}")[-1]: e for e in root.iter()}
print("licence file: signed:", "Signature" in tags, "| tied to a machine:", "Binding" in tags or "MachineBindings" in tags)
for name in ("StopDate", "UpdateDate"):
    value = tags[name].attrib.get("Value", "") if name in tags else ""
    if not value: continue
    try: past = datetime.fromisoformat(value.replace("Z", "+00:00")).replace(tzinfo=timezone.utc) < datetime.now(timezone.utc)
    except ValueError: continue
    print(f"licence file: {name} is in the past:", past)
