"""Makes PrintMarkTestCjk-Regular.ttf, the CJK test font of the theme fallback font tests (typography.fallback-fonts).

The font is a derived work of Noto Sans JP (SIL Open Font License, Version 1.1): the regular weight of the variable font,
reduced to the few characters that the tests draw, without hinting and layout features, and renamed "PrintMark Test CJK"
(the original reserves the name "Source"). Only the result is committed (a few KB); the source is a 9.6 MB download:

    https://github.com/google/fonts/raw/main/ofl/notosansjp/NotoSansJP%5Bwght%5D.ttf
    SHA-256 of the file used: C2F3B4D463500A2DDCD3849CDED1FCEEB9FD6D1C32E6CBECD568453BA50FC68F

Usage (fontTools 4.66 or later):

    python make_cjk_font.py "NotoSansJP[wght].ttf" [PrintMarkTestCjk-Regular.ttf]
"""

import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

src = sys.argv[1]
dst = sys.argv[2] if len(sys.argv) > 2 else "PrintMarkTestCjk-Regular.ttf"

# The characters of the tests: the Japanese and Chinese words of the acceptance text, two more ideographs for the edge
# tests, the ideographic comma and full stop, one hiragana, one katakana, and the prolonged sound mark
text = "日本語中文世界漢字、。あアー"

font = TTFont(src)

# One instance of the regular weight; the result is a static TrueType font with plain glyf outlines
font = instancer.instantiateVariableFont(font, {"wght": 400})

# Subset to the characters, without hinting and without layout features (a CJK font has many, none is needed)
opts = subset.Options()
opts.layout_features = []
opts.hinting = False
opts.notdef_outline = True
opts.glyph_names = False
opts.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
opts.drop_tables += ["vhea", "vmtx", "VORG", "GSUB", "GPOS", "GDEF", "STAT", "MVAR", "HVAR", "avar", "fvar", "gvar"]
sub = subset.Subsetter(opts)
sub.populate(text=text)
sub.subset(font)

# Rename: the Reserved Font Name "Source" must not appear in the names of the derived font
family = "PrintMark Test CJK"
name = font["name"]
for record in list(name.names):
    if record.nameID in (1, 16):
        record.string = family
    elif record.nameID == 2 or record.nameID == 17:
        record.string = "Regular"
    elif record.nameID == 3:
        record.string = family + " Regular"
    elif record.nameID == 4:
        record.string = family + " Regular"
    elif record.nameID == 6:
        record.string = "PrintMarkTestCJK-Regular"
for record in list(name.names):
    if record.nameID in (7, 8, 9, 10, 11, 12, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25):
        name.removeNames(nameID=record.nameID)

# Embedding allowed, a regular upright weight
font["OS/2"].fsType = 0
font["OS/2"].usWeightClass = 400

font.save(dst)
print("ok", len(font.getGlyphOrder()), "glyphs")
