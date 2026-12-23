# Test font fixtures

`PrintMarkTestCff-Regular.otf` is a CFF-flavored OpenType font that stands for a custom theme font in the tests
(`PrintMarkLibrary_CustomCffFont_*`). It is a derived work of Liberation Sans Regular 2.1.5, reduced to printable ASCII
(96 glyphs, with its `GPOS` kerning), its TrueType outlines converted to CFF outlines, and renamed "PrintMark Test CFF"
because the original name is reserved. `make_cff.py` (fontTools) regenerates it from `LiberationSans-Regular.ttf` of the
`DemaConsulting.Fonts.Liberation` package (the same bytes as Liberation Fonts 2.1.5).

The font is licensed under the SIL Open Font License, Version 1.1; the license and the copyright notices of the
original are in `OFL-LICENSE.txt`.
