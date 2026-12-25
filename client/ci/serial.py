#!/usr/bin/env python3
"""Finds the serial for Unity's command line: UNITY_SERIAL, or the one inside the licence file in UNITY_LICENSE.

  python3 -I client/ci/serial.py <file to write it to>

The founder decided to use their own Personal licence this way (2026-12-25). Everything Unity could print of it is first
handed to GitHub as a mask, because the log is public. It never prints the serial otherwise, and never an error with a value.
"""
import base64, os, re, sys
import xml.etree.ElementTree as ET

SERIAL = re.compile(r"[A-Z][A-Z0-9](?:-[A-Z0-9]{4}){5}")


def from_file(text):
    """(serial, other values in the file that lead to it)"""
    try: root = ET.fromstring(text.strip())
    except ET.ParseError: sys.exit("serial: UNITY_LICENSE is not the content of a .ulf file")
    values = {e.tag.split("}")[-1]: e.attrib.get("Value", "") for e in root.iter()}
    data = values.get("DeveloperData", "")
    try: serial = base64.b64decode(data)[4:].decode("ascii").strip("\0 \n")
    except ValueError: serial = ""
    return serial, [data, values.get("SerialMasked", ""), values.get("SerialHash", ""), values.get("MachineID", "")]


def forms(serial):
    """The serial, and the ways Unity shortens it."""
    parts = serial.split("-")
    yield serial
    yield serial.replace("-", "")
    yield base64.b64encode(serial.encode()).decode()
    for hidden in range(1, len(parts)):
        yield "-".join(parts[:-hidden] + ["XXXX"] * hidden)
        yield "-".join(parts[:-hidden])


def masked(env, out):
    """(serial, other values in the licence file), after GitHub was told to hide them all. Ends here when there is no serial."""
    serial, others = env.get("UNITY_SERIAL", "").strip(), []
    if not serial and env.get("UNITY_LICENSE"): serial, others = from_file(env["UNITY_LICENSE"])
    good = bool(SERIAL.fullmatch(serial))
    for value in [*(forms(serial) if good else [serial]), *others]:
        for line in value.splitlines(): # an order to GitHub ends with the line, and % begins a code in it
            if len(line) >= 6: out.write(f"::add-mask::{line.replace('%', '%25')}\n")
    out.flush()
    if not good: sys.exit("serial: no serial found in the secrets")
    return serial, others


def main(target, env, out):
    serial, _ = masked(env, out)
    fd = os.open(target, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    with os.fdopen(fd, "w") as file: file.write(serial)
    out.write("serial: found\n")


if __name__ == "__main__": main(sys.argv[1], os.environ, sys.stdout)
