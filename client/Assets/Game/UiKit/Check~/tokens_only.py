"""tokens_only: no screen has a color, a size or a font of its own (design add-on 4.4).

A screen is made of parts, and only the look says how parts look. So outside UiKit nothing may set a color, the size of letters or
a font, neither in C# nor in USS, UXML or a layout file. Measures in a layout (rect) are places, not looks: they are fine.

    python3 -I tokens_only.py <client/Assets/Game>     0 all well, 1 something loose, 2 could not start
"""
import json
import re
import sys
from pathlib import Path

# Code that is older than the kit, and the ticket that moves it to the parts. Whoever moves it takes the line out: a line that no longer
# finds anything is red too, so none is forgotten.
NOT_YET = {
    "Boot/StartView.cs": "T-077",
    "BuildInfo/BuildInfoPanel.cs": "T-077",
    "BattleView/PlainControls.cs": "T-021",
    "BattleView/BattleStage.cs": "T-034",
    "BattleView/PlainPictures.cs": "T-034",
}

# What is there before any look is loaded, value by value.
BEFORE_ANY_LOOK = {("App/SceneFrame.cs", "Color.black")}  # the camera behind everything clears to black

CSHARP = [
    ("color", re.compile(r"\bnew\s+(?:UnityEngine\.)?Color(?:32)?\s*[({]")),
    # new(...) and new Vector4(...) that become a color by what stands on the left: a variable of that kind, or a name such as backgroundColor.
    ("color", re.compile(r"\bColor(?:32)?\??\s+\w+\s*(?:\{[^{}]*\}\s*)?=>?\s*new\s*(?:(?:UnityEngine\.)?Vector4\s*)?\(")),
    ("color", re.compile(r"\b\w*[cC]olor(?:32)?\s*=\s*new\s*(?:(?:UnityEngine\.)?Vector4\s*)?\(")),
    ("color", re.compile(r"\(\s*(?:UnityEngine\.)?Color(?:32)?\s*\)\s*new\b")),
    ("color", re.compile(r"\bColor(?:32)?\.(?!clear\b)(?:red|green|blue|white|black|yellow|cyan|magenta|gray|grey|HSVToRGB|Lerp)\b")),
    ("color", re.compile(r"\bTryParseHtmlString\b")),
    ("color", re.compile(r"\"#(?:[0-9a-fA-F]{3,4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})\"")),
    ("size", re.compile(r"\b(?:fontSize|fontSizeMin|fontSizeMax|characterSize)\s*=(?!=)")),
    ("font", re.compile(r"\b(?:unityFont|unityFontDefinition|font|fontSharedMaterial|fontAsset)\s*=(?!=)")),
    ("font", re.compile(r"\b(?:CreateFontAsset|CreateDynamicFontFromOSFont)\b|\bLoad<(?:\w+\.)*(?:Font|FontAsset|TMP_FontAsset)>")),
]
STYLES = [
    ("color", re.compile(r"#[0-9a-fA-F]{3,8}\b|\brgba?\s*\(|(?:^|[\s;{\"-])color\s*:\s*[a-z]", re.M)),
    ("size", re.compile(r"font-size\s*:")),
    ("font", re.compile(r"-unity-font(?:-definition)?\s*:")),
]
# What a layout may say about looks is a name, never a value.
LAYOUT_NAMES = ("tint", "role", "flagTint")
LAYOUT_LOOSE = {"color": "color", "size": "size", "fontSize": "size", "font": "font", "outline": "color"}


def without_comments(text):
    """The same text with comments blanked out, so that lines keep their numbers. Strings stay."""
    parts = re.compile(r'@?"(?:\\.|[^"\\])*"|//[^\n]*|/\*.*?\*/', re.S)
    return parts.sub(lambda m: m.group() if m.group()[0] in '@"' else re.sub(r"[^\n]", " ", m.group()), text)


def in_text(text, rules):
    text = without_comments(text)
    for kind, rule in rules:
        for found in rule.finditer(text):
            yield text.count("\n", 0, found.start()) + 1, kind, found.group().strip()


def in_layout(text):
    for element in json.loads(text).get("elements", []):
        for key, value in element.items():
            if key in LAYOUT_LOOSE:
                yield 0, LAYOUT_LOOSE[key], f'{element.get("id")}: {key}'
            elif key in LAYOUT_NAMES and not re.fullmatch(r"[A-Za-z]\w*", str(value)):
                yield 0, "color", f'{element.get("id")}: {key} = {value}'


def rooms(root):
    """Folders of assemblies that no build for players compiles: rooms for builders, such as the lab for figures. Players see no screen there."""
    closed = re.compile(r'"defineConstraints"\s*:\s*\[\s*"UNITY_EDITOR \|\| DEVELOPMENT_BUILD"\s*\]')
    return [p.parent for p in root.rglob("*.asmdef") if closed.search(p.read_text(encoding="utf-8-sig"))]


def check(root, not_yet=None):
    root, faults, used = Path(root), [], set()
    not_yet = NOT_YET if not_yet is None else not_yet
    files = [p for p in sorted(root.rglob("*")) if p.is_file() and not any(part.endswith("~") for part in p.relative_to(root).parts)]
    read, closed = 0, rooms(root)
    for path in files:
        name = path.relative_to(root).as_posix()
        inside = name.split("/")
        layout = name.endswith(".layout.json")
        # The kit itself turns names into values. Its sample screens are screens like all others. Tests, editor tools and rooms for
        # builders show nothing to a player.
        if (inside[0] == "UiKit" and not layout) or "Tests" in inside or "Editor" in inside or any(room in path.parents for room in closed):
            continue
        if layout:
            found = list(in_layout(path.read_text(encoding="utf-8")))
        elif path.suffix == ".cs":
            found = list(in_text(path.read_text(encoding="utf-8-sig"), CSHARP))
        elif path.suffix in (".uss", ".uxml", ".tss"):
            found = list(in_text(path.read_text(encoding="utf-8-sig"), STYLES))
        else:
            continue
        read += 1
        found = [f for f in found if (name, f[2]) not in BEFORE_ANY_LOOK]
        if found and name in not_yet:
            used.add(name)
            continue
        faults += [f"{name}:{line}: a loose {kind}: {what}" for line, kind, what in found]
    for name in not_yet:
        if (root / name).exists() and name not in used:
            faults.append(f"{name}: is clean now, so take it out of NOT_YET")
    return faults, read


def main(args):
    if len(args) != 1 or not Path(args[0]).is_dir():
        print(__doc__)
        return 2
    faults, read = check(args[0])
    if not read:
        print("tokens_only: there is nothing to read in", args[0])
        return 2
    for fault in faults:
        print("  " + fault)
    print(f"tokens_only: {'FAILED, ' + str(len(faults)) + ' faults' if faults else 'ok'}, {read} files. Colors, sizes and fonts belong into look.json, screens use parts (UiKit/README.md)")
    return 1 if faults else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
