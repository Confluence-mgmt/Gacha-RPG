"""Whether a file is a picture and nothing else. A PNG can carry words, a place and an author, and more behind its end, and nobody sees that."""
import struct, zlib

# Numbers only: colors, size on paper, time of saving.
PLAIN = {b"IHDR", b"PLTE", b"tRNS", b"IDAT", b"IEND", b"sRGB", b"gAMA", b"cHRM", b"sBIT", b"pHYs", b"tIME"}
MOST = 4096  # pixels on one side


def fault(data):
    """What is wrong with it, or "". The words never hold anything from the file but the kind of a part."""
    if data[:8] != b"\x89PNG\r\n\x1a\n": return "no PNG file"
    at, packed, seen = 8, [], []
    while at + 12 <= len(data):
        size, kind = struct.unpack(">I4s", data[at:at + 8])
        body = data[at + 8:at + 8 + size]
        if len(body) != size or data[at + 8 + size:at + 12 + size] != struct.pack(">I", zlib.crc32(kind + body)): return "broken or cut off"
        if kind not in PLAIN: return "more than a picture in it: " + ("a part " + kind.decode("ascii") if kind.isalpha() and kind.isascii() else "a strange part")
        if not seen and kind != b"IHDR" or kind == b"IHDR" and (seen or size != 13): return "broken at its start"
        if size > 768 and kind != b"IDAT": return "a part that is too large"
        seen.append(kind)
        if kind == b"IHDR": width, height, depth, color, *rest = struct.unpack(">IIBBBBB", body)
        if kind == b"IDAT": packed.append(body)
        at += 12 + size
        if kind == b"IEND": break
    if not seen or seen[-1] != b"IEND": return "cut off"
    if at != len(data): return "more behind its end"
    if not (0 < width <= MOST and 0 < height <= MOST and depth == 8 and color in (2, 6) and rest == [0, 0, 0]): return "not a picture as Unity writes it"
    want = height * (1 + width * (3 if color == 2 else 4))
    unpack = zlib.decompressobj()
    try: got = unpack.decompress(b"".join(packed), want + 1)
    except zlib.error: return "broken pixels"
    if len(got) != want or not unpack.eof or unpack.unused_data: return "more or less in it than its pixels"
    return ""
