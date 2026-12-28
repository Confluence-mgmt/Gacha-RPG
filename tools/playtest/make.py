#!/usr/bin/env python3
"""Makes the folder that somebody downloads to try the whole game on Windows (T-211). It runs on Linux, and the result on Windows.

  python3 -I tools/playtest/make.py <new folder>

<new folder>/game   Start.cmd, Stop.cmd, Gifts.cmd, "Start over.cmd", the page to read, program/ (our server with all of .NET, the config, Postgres 16) and licences/
<new folder>/robot  the player without a screen that tries it in .github/workflows/playtest.yml. Nobody else gets it

Everybody can download it, because the repo is public. So all of it is searched for keys, by the search of tools/phone. One find, and there is no folder "game".
"""
import hashlib, json, os, re, shutil, subprocess, sys, tempfile, zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT, HERE = Path(__file__).resolve().parents[2], Path(__file__).resolve().parent
sys.path[:0] = [str(ROOT / "tools/phone")]
import check_app  # ours

# The package of the makers' own page, https://www.postgresql.org/download/windows/ ("zip archive"), put together by EDB. The hash is of the file that we looked into on 28 December 2026.
POSTGRES = "https://get.enterprisedb.com/postgresql/postgresql-16.16-1-windows-x64-binaries.zip"
POSTGRES_SHA256 = "5c0d06f3d26a929ecb36dd931409f1e51a4181355794a259b90aae8bffc57a9f"
# Out of 2 GB only what a server needs. The programs, and every library that they ask for (objdump -p).
PROGRAMS = ("postgres.exe", "initdb.exe", "pg_ctl.exe", "libpq.dll", "libintl-9.dll", "libiconv-2.dll", "zlib1.dll", "libssl-3-x64.dll", "libcrypto-3-x64.dll", "icuin67.dll", "icuuc67.dll", "icudt67.dll",
            "libxml2.dll", "liblz4.dll", "libzstd.dll")
SHARE = re.compile(r"pgsql/share/([^/]+\.(sample|bki|sql|txt)|(timezone|timezonesets|tsearch_data)/.+|extension/plpgsql[^/]*)$")
LIBRARIES = re.compile(r"pgsql/lib/(plpgsql|dict_snowball|\w+_and_\w+)\.dll$")
POSTGRES_LICENCES = ("pgsql/server_license.txt", "pgsql/commandlinetools_3rd_party_licenses.txt")

# Two of its libraries are under the LGPL, which asks for its text, that of the GPL and the way to the source. They lie there as files of their own, so everybody can put others in their place.
# The versions are what the files say of themselves. The texts are those that every Debian and Ubuntu has.
LGPL = {"libintl-9.dll": ("libintl, a part of GNU gettext 0.19.8", "https://ftp.gnu.org/gnu/gettext/gettext-0.19.8.tar.gz"),
        "libiconv-2.dll": ("GNU libiconv 1.15", "https://ftp.gnu.org/gnu/libiconv/libiconv-1.15.tar.gz")}
GNU_TEXTS = {"LGPL-3": "e3a994d82e644b03a792a930f574002658412f62407f5fee083f2555c5f23118", "GPL-3": "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986"}

GOOD = {"MIT", "Apache-2.0", "PostgreSQL", "BSD-3-Clause", "BSD-2-Clause"}
# Packages that name no licence by its short name, looked up by hand: {id: (licence, where)}
BY_HAND = {name: ("MIT", "https://github.com/Cysharp/MasterMemory/blob/3.0.4/LICENSE") for name in ("MasterMemory", "MasterMemory.Annotations")}


# https://opensource.org/license/mit
MIT = """The MIT License, for every line above that says MIT. The copyright is that of the names in the line.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without
limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following
conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT
SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR
OTHER DEALINGS IN THE SOFTWARE.
"""


class Fault(Exception): pass


def run(*command):
    if subprocess.run([str(part) for part in command], cwd=ROOT).returncode: raise Fault(f"{Path(str(command[0])).name} {command[1]} did not work")


def publish(project, target):
    run("dotnet", "publish", HERE / project, "-c", "Release", "-r", "win-x64", "--self-contained", "true", "-p:DebugType=none", "-p:PublishDocumentationFiles=false", "--nologo", "-v", "quiet", "-o", target)


def fetch(folder):
    file = folder / "postgres.zip"
    if subprocess.run(["curl", "-fsSL", "--retry", "4", "--max-time", "300", "-o", str(file), POSTGRES]).returncode: raise Fault(f"could not download {POSTGRES}")
    with open(file, "rb") as data: found = hashlib.file_digest(data, "sha256").hexdigest()
    if found != POSTGRES_SHA256: raise Fault("Postgres does not have the pinned hash")
    return file


def wanted(name):
    """Where a file of the package goes, or None."""
    if name.startswith("pgsql/bin/"): return name.removeprefix("pgsql/") if name.removeprefix("pgsql/bin/") in PROGRAMS else None
    return name.removeprefix("pgsql/") if SHARE.match(name) or LIBRARIES.match(name) else None


def unpack(file, target, licences):
    with zipfile.ZipFile(file) as packed:
        names = packed.namelist()
        missing = [name for name in [*(f"pgsql/bin/{one}" for one in PROGRAMS), *POSTGRES_LICENCES] if name not in names]
        if missing: raise Fault(f"the package of Postgres has no {', '.join(missing)}")
        for name in names:
            if place := wanted(name): write(target / place, packed.read(name))
        for name in POSTGRES_LICENCES: write(licences / "postgres" / Path(name).name, packed.read(name))


def write(file, data):
    file.parent.mkdir(parents=True, exist_ok=True)
    file.write_bytes(data)


def gnu(licences, texts=Path("/usr/share/common-licenses")):
    """Puts the two texts beside the others and says what they are for."""
    for name, known in GNU_TEXTS.items():
        text = (texts / name).read_bytes() if (texts / name).is_file() else b""
        if hashlib.sha256(text).hexdigest() != known: raise Fault(f"the text of the {name} is not on this machine, or it is another one")
        write(licences / "postgres" / f"{name}.txt", text)
    return "".join(f"{file}: {what}, unchanged. GNU Lesser General Public License, version 3 (postgres/LGPL-3.txt and postgres/GPL-3.txt). Its source: {source}\n" for file, (what, source) in LGPL.items())


def licence_of(nuspec):
    """(short name or None, address, whose it is) as the package says it itself."""
    data = {one.tag.rpartition("}")[2]: one for one in ET.fromstring(nuspec).iter()}
    one = data.get("license")
    return (one.text.strip() if one is not None and one.get("type") == "expression" else None), next((data[name].text for name in ("projectUrl", "licenseUrl") if name in data and data[name].text), ""), " ".join(next((data[name].text for name in ("copyright", "authors") if name in data and data[name].text), "").split())


def packages(program, cache, licences):
    """The licence of every package that .NET took into the program, and its texts. One without a licence that we know stops everything."""
    lines, unknown = [], []
    libraries = json.loads((program / "Game.Playtest.deps.json").read_text(encoding="utf-8"))["libraries"]
    all_names = {name.partition("/")[0] + "/" for name in libraries}
    for name, about in sorted(libraries.items()):
        # A "reference" is a file out of a package that has a line of its own: PrivateAssets in Game.Server.csproj.
        if about["type"] == "project" or about["type"] == "reference" and f"{name.partition('/')[0].removesuffix('.Reference')}/" in all_names: continue
        own, version = name.removeprefix("runtimepack.").split("/")
        folder = cache / own.lower() / version.lower()
        nuspec = next(folder.glob("*.nuspec"), None)
        if nuspec is None: unknown.append(f"{name}: the package is not on this machine"); continue
        short, address, whose = licence_of(nuspec.read_bytes())
        if short is None and own in BY_HAND: short, address = BY_HAND[own]
        if short not in GOOD: unknown.append(f"{name}: {short or 'names no licence'} {address}"); continue
        lines.append(f"{own} {version}: {short}, {address}, {whose}")
        for text in folder.iterdir():
            if text.is_file() and re.match(r"(licen[cs]e|notice|third-?party-?notices?)", text.name, re.I): write(licences / "packages" / own / (text.stem + ".txt"), text.read_bytes())
    if unknown: raise Fault("nobody has looked at the licence of:\n  " + "\n  ".join(unknown))
    return lines


# Google's library for signing in reads files with keys, so it holds the words that stand around one, and no key. The search takes that for a key. Looked into on 28 December 2026: only this very file
# passes, as Google gives it to everybody on nuget.org. Another version is searched like all the rest, and somebody has to look into it again.
LOOKED_INTO = {"57d7bdb3b614b57f98e1586696dc3b4b0dd521bb153ac70f6cff66b421936f4f": "Google.Apis.Auth.dll"}  # by SHA-256


def public(files):
    """{name: its texts} of the files that somebody has looked into, for check_app.keys."""
    return {Path(name).name: set(check_app.words(data)) for name, data in files if LOOKED_INTO.get(hashlib.sha256(data).hexdigest()) == Path(name).name}


def search(folder):
    """The places with a key, by the search that the files for phones go through."""
    files = [(str(file.relative_to(folder)), file.read_bytes()) for file in sorted(folder.rglob("*")) if file.is_file()]
    return check_app.keys([inside for name, data in files for inside in check_app.contents(name, data)], {}, [], public(files)), len(files)


def main(target):
    target.mkdir(parents=True)  # red when it is there: only what was looked through may lie in it
    cache = Path(os.environ.get("NUGET_PACKAGES") or Path.home() / ".nuget/packages")
    with tempfile.TemporaryDirectory(dir=target) as temp:
        game, licences = Path(temp, "game"), Path(temp, "game/licences")
        publish("Game.Playtest", game / "program")
        publish("Game.Playtest.Robot", Path(temp, "robot"))
        unpack(fetch(Path(temp)), game / "program/postgres", licences)
        lesser = gnu(licences)
        about = packages(game / "program", cache, licences)
        write(licences / "READ ME.txt", ("What lies in the folder \"program\" beside our own game, and under which licence.\n\nPostgreSQL 16.16 for Windows, unchanged, a part of the package of EDB: PostgreSQL License. Its text, and those of the "
              f"libraries that come with it, are in the folder postgres.\n{POSTGRES}\n\nTwo of these libraries are under the LGPL. You may put another version of them in the place of the file:\n{lesser}\nThe libraries of our server. Their texts are in the folder packages, where the package brings one.\n\n" + "\n".join(about) + "\n\n" + MIT).replace("\n", "\r\n").encode())
        for file in sorted((HERE / "windows").glob("*.cmd")): write(game / file.name, re.sub(rb"\r?\n", b"\r\n", file.read_bytes()))
        write(game / "READ ME.txt", re.sub(rb"\r?\n", b"\r\n", (HERE / "README.md").read_bytes().partition(b"\n---\n")[0]))
        finds, count = search(game)
        more, _ = search(Path(temp, "robot"))
        if finds + more: raise Fault("nothing is handed over, because of:\n  " + "\n  ".join(finds + more))
        for name in ("game", "robot"): Path(temp, name).rename(target / name)
    size = sum(file.stat().st_size for file in (target / "game").rglob("*") if file.is_file())
    print(f"make: ok, {count} files, {size / 1e6:.0f} MB, all looked through")


if __name__ == "__main__":
    if len(sys.argv) != 2: sys.exit(__doc__)
    try: main(Path(sys.argv[1]).resolve())
    except (Fault, check_app.Fault) as fault: sys.exit(f"make: STOPPED, {fault}")
