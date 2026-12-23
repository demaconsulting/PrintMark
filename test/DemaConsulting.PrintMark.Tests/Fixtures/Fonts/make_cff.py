import sys
from fontTools.ttLib import TTFont, newTable
from fontTools import subset
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.t2CharStringPen import T2CharStringPen

src, dst = sys.argv[1], sys.argv[2]

# Optional third argument "--no-space": leave U+0020 out of the font (the glyph and the cmap entry), to test text in a
# theme font that has no space; the family is then named "PrintMark Test CFF No Space"
no_space = len(sys.argv) > 3 and sys.argv[3] == "--no-space"

# Subset to printable ASCII, keeping kerning
opts = subset.Options()
opts.layout_features = ["kern"]
opts.glyph_names = True
opts.notdef_outline = True
opts.name_IDs = ["*"]
font = TTFont(src)
sub = subset.Subsetter(opts)
sub.populate(unicodes=list(range(0x21 if no_space else 0x20, 0x7F)))
sub.subset(font)

glyph_order = font.getGlyphOrder()
glyph_set = font.getGlyphSet()
cmap = font.getBestCmap()
upm = font["head"].unitsPerEm

pen_strings = {}
advances = {}
for name in glyph_order:
    pen = T2CharStringPen(glyph_set[name].width, glyph_set)
    glyph_set[name].draw(pen)
    pen_strings[name] = pen.getCharString()
    advances[name] = (glyph_set[name].width, 0)

family = "PrintMark Test CFF No Space" if no_space else "PrintMark Test CFF"
fb = FontBuilder(upm, isTTF=False)
fb.setupGlyphOrder(glyph_order)
fb.setupCharacterMap(cmap)
fb.setupCFF("PrintMarkTestCFFNoSpace-Regular" if no_space else "PrintMarkTestCFF-Regular", {"FullName": family + " Regular"}, pen_strings, {})
fb.setupHorizontalMetrics({n: (font["hmtx"][n][0], 0) for n in glyph_order})
hhea = font["hhea"]
fb.setupHorizontalHeader(ascent=hhea.ascent, descent=hhea.descent, lineGap=hhea.lineGap)
fb.setupNameTable({"familyName": family, "styleName": "Regular",
                   "copyright": "Derived from Liberation Sans 2.1.5, Copyright (c) 2010 Google Corporation with Reserved Font Arimo, Tinos and Cousine. Copyright (c) 2012 Red Hat, Inc. with Reserved Font Name Liberation. Licensed under the SIL Open Font License, Version 1.1.",
                   "licenseDescription": "This Font Software is licensed under the SIL Open Font License, Version 1.1.",
                   "licenseInfoURL": "https://scripts.sil.org/OFL"})
fb.setupOS2(sTypoAscender=hhea.ascent, sTypoDescender=hhea.descent, sTypoLineGap=hhea.lineGap,
            usWinAscent=font["OS/2"].usWinAscent, usWinDescent=font["OS/2"].usWinDescent,
            sxHeight=font["OS/2"].sxHeight, sCapHeight=font["OS/2"].sCapHeight, fsType=0)
fb.setupPost()
fb.font["GPOS"] = font["GPOS"]
if "GDEF" in font:
    fb.font["GDEF"] = font["GDEF"]
fb.save(dst)
print("ok", len(glyph_order), "glyphs")
