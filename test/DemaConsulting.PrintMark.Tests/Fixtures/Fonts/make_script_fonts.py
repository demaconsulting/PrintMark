"""Makes the TrueType fixtures that stand for fonts installed on a machine (the tests of --system-fonts).

Usage: python make_script_fonts.py

The fonts are drawn from scratch (simple outlines, no third-party glyph data), so they carry no third-party license.
Each glyph is a plain box with a different height per code point, which makes the characters tell apart in a test.
The files written next to this script:

- PrintMarkTestScripts-Regular.ttf: family "PrintMark Test Scripts", embedding allowed (fsType 0), with the letter A
  (which the bundled fonts have too, 1000 units wide), a CJK ideograph, a second ideograph, a Hangul syllable, a Thai
  letter, a Devanagari letter, and an Arabic letter.
- PrintMarkTestScripts-Bold.ttf: the bold face of the same family with the first ideograph only.
- PrintMarkTestLocked-Regular.ttf: family "PrintMark Test Locked" (sorts before "PrintMark Test Scripts"), whose license
  flag forbids embedding (fsType 2, restricted license), with the first ideograph and a third ideograph.
- PrintMarkTestBroken-Regular.ttf: family "PrintMark Test Broken" (sorts first), a font whose header and character map
  are well formed but whose outlines are damaged, so that the PDF library refuses to load it; it has the first ideograph
  and a fourth ideograph.
"""

import os
import struct

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

HERE = os.path.dirname(os.path.abspath(__file__))

IDEOGRAPH = 0x4E2D  # U+4E2D
IDEOGRAPH_2 = 0x6587  # U+6587
IDEOGRAPH_3 = 0x4E2E  # U+4E2E, only in the locked font
IDEOGRAPH_4 = 0x4E2F  # U+4E2F, only in the broken font
HANGUL = 0xD55C
THAI = 0x0E01
DEVANAGARI = 0x0915
ARABIC = 0x0627
LATIN_A = 0x0041


def box(height):
    pen = TTGlyphPen(None)
    pen.moveTo((100, 0))
    pen.lineTo((100, height))
    pen.lineTo((900, height))
    pen.lineTo((900, 0))
    pen.closePath()
    return pen.glyph()


def build(file_name, family, style, characters, bold=False, fs_type=0):
    names = [".notdef"] + [f"uni{c:04X}" for c in characters]
    fb = FontBuilder(1000, isTTF=True)
    fb.setupGlyphOrder(names)
    fb.setupCharacterMap({c: f"uni{c:04X}" for c in characters})
    glyphs = {".notdef": box(700)}
    for index, c in enumerate(characters):
        glyphs[f"uni{c:04X}"] = box(500 + (index * 60))
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics({name: (1000, 100) for name in names})
    fb.setupHorizontalHeader(ascent=880, descent=-120)
    fb.setupNameTable({"familyName": family, "styleName": style})
    fb.setupOS2(
        sTypoAscender=880,
        sTypoDescender=-120,
        usWinAscent=880,
        usWinDescent=120,
        usWeightClass=700 if bold else 400,
        fsSelection=0x20 if bold else 0x40,
        fsType=fs_type,
    )
    fb.setupPost()
    fb.font["head"].macStyle = 1 if bold else 0
    path = os.path.join(HERE, file_name)
    fb.save(path)
    return path


def damage_outlines(path):
    """Overwrites the glyph table with bytes that are no outlines, keeping every table directory entry."""
    with open(path, "rb") as stream:
        data = bytearray(stream.read())
    tables = struct.unpack(">H", data[4:6])[0]
    for index in range(tables):
        entry = 12 + 16 * index
        if bytes(data[entry:entry + 4]) == b"glyf":
            offset, length = struct.unpack(">II", data[entry + 8:entry + 16])
            data[offset:offset + length] = b"\xff" * length
    with open(path, "wb") as stream:
        stream.write(data)


build(
    "PrintMarkTestScripts-Regular.ttf",
    "PrintMark Test Scripts",
    "Regular",
    [LATIN_A, IDEOGRAPH, IDEOGRAPH_2, HANGUL, THAI, DEVANAGARI, ARABIC],
)
build("PrintMarkTestScripts-Bold.ttf", "PrintMark Test Scripts", "Bold", [IDEOGRAPH], bold=True)
build("PrintMarkTestLocked-Regular.ttf", "PrintMark Test Locked", "Regular", [IDEOGRAPH, IDEOGRAPH_3], fs_type=2)
damage_outlines(build("PrintMarkTestBroken-Regular.ttf", "PrintMark Test Broken", "Regular", [IDEOGRAPH, IDEOGRAPH_4]))
