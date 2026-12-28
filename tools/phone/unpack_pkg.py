#!/usr/bin/env python3
"""Unpacks the files of an installer package of macOS (.pkg). Unity gives its Android part for Linux in this form only.

  python3 -I tools/phone/unpack_pkg.py <file.pkg> <new folder>

A .pkg is a xar archive: a table in XML, then the files. The one called Payload is a cpio archive ("odc"), packed with gzip.
https://github.com/apple-oss-distributions/xar, https://www.gnu.org/software/cpio/manual/ (format odc)
Python and nothing else, so that it does not matter what a machine has installed.
"""
import gzip, os, struct, sys, zlib
import xml.etree.ElementTree as ET
from pathlib import Path


class Part:
    """Some bytes in the middle of a file, to read from."""
    def __init__(self, file, start, size): self.file, self.left = file, size; file.seek(start)
    def read(self, most=-1):
        data = self.file.read(self.left if most < 0 else min(most, self.left))
        self.left -= len(data)
        return data


def payload(file):
    magic, header, _, packed, _, _ = struct.unpack(">4sHHQQI", file.read(28))
    if magic != b"xar!": sys.exit("unpack_pkg: this is no .pkg")
    file.seek(header)
    table = ET.fromstring(zlib.decompress(file.read(packed)))
    data = [one.find("data") for one in table.iter("file") if one.findtext("name") == "Payload"]
    if len(data) != 1: sys.exit(f"unpack_pkg: {len(data)} payloads, and one was expected")
    return Part(file, header + packed + int(data[0].findtext("offset")), int(data[0].findtext("length")))


def unpack(cpio, target):
    def exactly(size):
        data = cpio.read(size)
        if len(data) != size: sys.exit("unpack_pkg: the package ends in the middle")
        return data
    count = 0
    while True:
        head = exactly(76)
        if head[:6] != b"070707": sys.exit("unpack_pkg: the payload is no cpio archive of the kind odc")
        mode, name_size, size = int(head[18:24], 8), int(head[59:65], 8), int(head[65:76], 8)
        name = exactly(name_size)[:-1].decode()
        if name == "TRAILER!!!": return count
        path = target / name
        if name.startswith("/") or ".." in Path(name).parts: sys.exit(f"unpack_pkg: a path that leads outside: {name}")
        kind = mode & 0o170000
        if kind == 0o040000: path.mkdir(parents=True, exist_ok=True); continue
        path.parent.mkdir(parents=True, exist_ok=True)
        if kind == 0o120000: os.symlink(exactly(size).decode(), path); continue
        if kind != 0o100000: sys.exit(f"unpack_pkg: neither a file nor a folder: {name}")
        with open(path, "xb") as out:
            while size: piece = exactly(min(size, 1 << 20)); out.write(piece); size -= len(piece)
        path.chmod(mode & 0o777 | 0o200)
        count += 1


if __name__ == "__main__":
    if len(sys.argv) != 3: sys.exit(__doc__)
    folder = Path(sys.argv[2])
    folder.mkdir(parents=True)
    with open(sys.argv[1], "rb") as pkg, gzip.open(payload(pkg)) as cpio: files = unpack(cpio, folder)
    print(f"unpack_pkg: ok, {files} files")
