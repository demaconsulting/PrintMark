### PageLayerPainter Verification

This document describes the unit-level verification strategy for the `PageLayerPainter` unit, including the header and
footer rows that its second source file paints.

#### Verification Approach

The unit is verified by unit tests in `Layout/PageLayerPainterTests.cs`. Each test binds a page template with the layers
or the header it needs from a small YAML theme text, lays out one or two small parts through `Paginator.Paginate` (which
is the only caller of the painter), and asserts on the decoration and the running text of the resulting page: the
shapes, pictures, text blocks, and rules with their bounds, colors, opacity, rotation, and drawing order, the lines of
text with their positions and structure elements, and the diagnostics. `BoxMath`, `LineBreaker`, `FontLibrary`, the
block layouter, the page template and its binder, and the field template are documented dependencies and are used for
real; the picture test uses a real image library with a scratch folder that holds a test PNG, and the signatory layer
tests in `Layout/SignatoriesLayerTests.cs` use the signatory model for real. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner; the picture test writes a small PNG into a scratch folder.

#### Acceptance Criteria

All scenarios below pass on every target framework. A shape in the wrong place, with the wrong color or opacity, a layer
on a page of the wrong side or without its condition, decoration in the wrong order around the content, text that is not
wrapped, aligned, or filled with its fields, text that overflows its box without a warning, a picture that is not
clipped or fitted as asked, a missing picture that stops the page or is not reported, a watermark that is content,
header cells that are not left, centered, and right inside the content width, or a missing rule is a failure.

#### Test Scenarios

- `PageLayerPainter_Paint_RectAndRuleLayers_PlaceShapes`: a rectangle layer gives a shape with its box, color, and
  opacity, and a double rule gives two thin shapes of the box width, one below the other.
- `PageLayerPainter_Paint_OnAndWhen_SelectThePages`: a layer for verso pages appears only on the second page, and a
  layer with a condition appears only when the metadata has a value for it.
- `PageLayerPainter_Paint_UnderAndOver_GoBeforeAndAfterTheContent`: the shape under the content comes before the first
  content line in the item list and the shape over it after.
- `PageLayerPainter_Paint_TextLayer_WrapsAlignsAndFillsFields`: the text is wrapped inside the box, each line is
  centered, the title field is filled in, and every line is content with a paragraph element.
- `PageLayerPainter_Paint_TextTooLongForItsBox_IsClippedAndReported`: lines that begin below the box are left out and
  one warning is reported, and the face of the text is that of the style, not a shrunk one.
- `PageLayerPainter_Paint_ImageLayer_FitsThePictureInItsBox`: a two-to-one picture in a square box covers it (twice as
  wide as the box, shifted left by half the overflow) or is contained in it (half as high as the box, centered).
- `PageLayerPainter_Paint_MissingImage_IsWarningAndLayerIsLeftOut`: a picture that is not there gives one warning that
  names the layer, no picture, and the other layer is still drawn.
- `PageLayerPainter_Paint_WatermarkLayer_IsRotatedDecorationText`: the watermark text block is rotated, translucent,
  marked as a watermark, and its line has the role decoration and no structure element.
- `PageLayerPainter_Paint_HeaderRow_PlacesCellsAndRule`: the left cell starts at the left margin, the center cell is
  centered, the right cell ends at the right margin, all as header text without a structure element, and the single rule
  has the content width and lies below the text.
- `PrintMarkLibrary_SignatoriesLayer_Box_DrawsBlocksWithBorderAndTagsThem` and
  `PrintMarkLibrary_SignatoriesLayer_BoxTooSmall_DropsRowsAndWarns` (in `Layout/SignatoriesLayerTests.cs`): the
  signatory blocks of a layer are drawn in the box with the border and tagged as content, and a box that is too small
  drops the rows that do not fit and warns.
