### ImageLibrary Verification

This document describes the unit-level verification strategy for the `ImageLibrary` unit.

#### Verification Approach

The pictures that are far wider or taller than a surface of pixels holds are verified in
`Layout/ImageLibraryWidePictureTests.cs` with the issue's SVG (a frame, a line with a marker, and a label with a
background filter) at 12000 by 600, 46446 by 3870, 3870 by 46446, and 20000 by 20000 units, and with a Mermaid diagram
of 120 boxes. A picture that the translator would draw is forced into pixels by a renderer (the test seam of the
library) that adds a paint server to the SVG that CanvasNet really gives, so the file that CanvasNet draws is the real
one. The renderer seam also stands in for CanvasNet where a size is needed that CanvasNet does not give (a natural size
beyond what any divisor reaches, a renderer that refuses every size).

The unit is verified by unit tests in `Layout/ImageLibraryFormatTests.cs` (every kind that CanvasNet draws besides the
rasters and SVG: a PDF page, a slide, a Visio page in a vsdx and a vsdm file, a model, and an equation, under every way
of giving the library its files, with the fragment and the attributes, and with the files that a composition or a model
links outside the roots), `Layout/ImageLibraryPictureOptionsTests.cs` (the theme, scale, size, background, and
parameters of a picture, as attributes and as the fragment, for a chart, a diagram, an equation, an SVG file, a PDF
page, a model, and a PNG file, under every way of giving the library its files, with the notes about the options that a
kind does not use and the cache key of the options), `Layout/ImageLibraryPictureTests.cs` (the raster pictures, the
lookup, the problems, and the pictures drawn as pixels), `Layout/ImageLibraryVectorTests.cs` (the vector drawings, their
fallbacks, and the adapter `PictureRenderer`), `Layout/ImageLibraryFileAccessTests.cs` (the files that a picture names,
with real files with unique content in a folder outside the roots of the scope), `Layout/ImageLibraryResourceTests.cs`
(the resolver: the search order, the limits, files held in memory, the overlay of memory over a scope, and the files
that a picture names itself, in memory), and `Layout/ImageLibraryCompilationCopyTests.cs` (the library of a compilation
of a loaded project) that create a library over a scratch directory (a `ScratchDirectory` of the FileScope shared
package, whose scope is the real file scope) or over files held in memory (`MemoryResources`), write small image files
and diagram sources into it (the generators of `TestImages.cs` make valid and damaged PNG files of every kind the unit
distinguishes, a plain JPEG, and an SVG; `TestFormats.cs` makes a PDF file, a PowerPoint presentation, and a Visio
drawing of two pages or slides, each filled with a color of its own, and an OpenSCAD model, so that no binary fixture is
checked in and the pixels of a PDF file tell which page was drawn), ask for pictures, and assert on the picture (size in
pixels, alpha, vector flag, drawing or image, fallback reason, link problems, identity for the cache) or on the problem
(code and message). CanvasNet and PdfKit are used for real because the unit exists to route between them: the tests
prove which route a file takes by its outcome (embedded unchanged, decoded, or drawn as a vector drawing). A library
without a resolver (`ImageLibrary.None`) proves the cases without files. The vector tests use the real rendering of
CanvasNet, in memory, for every kind of file access: a trusted scope, a contained scope (`Scope.Contained`, within and
block), memory, and no resolver. What cannot be had on demand is made with the internal constructor that takes the
renderer of vector sources (a function that gives an SVG, or fails) and with resolver doubles (`FaultyResolver`, which
fails to read a file that exists, and `ThrowingResolver`, which fails the test when it is asked, in
`Layout/ResolverDoubles.cs`); the tests of `PictureRenderer` call the real route. No scratch folder of the unit exists,
so the tests prove that no folder name is in a message by comparing the problems of the two routes instead of looking
for a name. Nothing else is mocked.

#### Test Environment

The tests need the CanvasNet and PdfKit packages that the test project already references, and write files only into
scratch directories that they delete (the tests over memory write none). The symbolic link cases of the chart data tests
need the privilege to create a link; they are skipped on a machine without it (a Windows machine without Developer Mode)
and fail in a run that requires links (`FILESCOPE_REQUIRE_LINKS=1`), while the junction and hard link cases run
everywhere.

#### Acceptance Criteria

All scenarios below pass on every target framework. An exception for a bad file, a file read outside the resolver, a
picture drawn twice for the same source and width, a diagram drawn twice for the same text, a page, slide, or model
drawn as pixels at a resolution that differs from the wanted one by more than ten percent, a missing report code or
reason, a raster picture that is redrawn, a vector drawing whose natural size differs from the natural size that
CanvasNet gives the same picture, a wide or tall vector picture that is dropped or refused for its natural size, a
vector picture that cannot be a drawing and is drawn as pixels at its natural size (or in more pixels than 8192 on a
side or 16 million in all, or than the style allows), a picture of extreme proportions (one unit across and 10000 high,
or the same on its side) that is dropped, refused for a side of the pixels, or given to CanvasNet with a width alone
that makes a side beyond 8192, a lowered resolution that is not noted, a note that fails a strict build, a refusal for
size that advises a smaller width, a diagram that touches a file when the resolver is missing or confines file access, a
message that holds a folder name, a picture that is drawn in part, a picture that is lost because it cannot be a
drawing, a file that a picture names that is read when the resolver refuses it (outside the roots of a scope) or that is
not read when the resolver allows it (inside the roots, or under a trusted scope), a search that goes on after a
refusal, a file system access when the files are in memory, or a cache that a compilation of a loaded project shares
with another is a failure.

#### Test Scenarios

- `ImageLibrary_TryGetPicture_PlainPng_PassedThrough`: a PNG is embedded unchanged with its size.
- `ImageLibrary_TryGetPicture_PngWithAlpha_KeepsAlpha`: a PNG with real transparency keeps its alpha channel.
- `ImageLibrary_TryGetPicture_InterlacedPng_DecodedToPixels`: an interlaced PNG, which the PDF library cannot embed
  as it is, is decoded to pixels with its size.
- `ImageLibrary_TryGetPicture_PngSubset_PassesThroughWhatPdfKitTakesAndDecodesTheRest`: 16-bit and fully transparent
  palette PNG files pass through, a partially transparent palette PNG is decoded and keeps its alpha.
- `ImageLibrary_TryGetPicture_DamagedPng_ReportedAsDamaged`: a PNG with a bad checksum is reported at once.
- `ImageLibrary_TryGetPicture_PalettePng_Usable`: a palette PNG is usable with its size.
- `ImageLibrary_TryGetPicture_Jpeg_PassedThrough`: a JPEG is embedded unchanged.
- `ImageLibrary_TryGetPicture_Bmp_DecodedToPixels`: a BMP is decoded to pixels.
- `ImageLibrary_TryGetPicture_GifAndTiff_DecodedToPixels`: a one-pixel GIF and a one-pixel TIFF (made by the test) are
  decoded to pixels with their size, not flagged as vector.
- `ImageLibrary_TryGetPicture_MalformedJpeg_NotDecodable`: a file with the signature of a JPEG and nothing else is
  reported as not decodable instead of throwing.
- `ImageLibrary_TryGet_PngWithAlpha_IsDecodedAndKeepsAlpha` and
  `ImageLibrary_TryGet_PlainPngJpegAndDamagedPng_PassThroughOrReportTheFigureProblem`: the image of a layer goes the
  same way as a picture of a figure: a PNG with alpha is decoded and keeps its alpha, a plain PNG and a JPEG are
  embedded unchanged, and a damaged PNG is reported with the reason that the figure path gives for it.
- `ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth`: an SVG that cannot be a drawing (it has a pattern,
  which the vector drawing refuses) has only its size when asked without a width, and is drawn as pixels once, at the
  resolution of the placed width; the picture keeps the natural size and the image has the pixels.
- `ImageLibrary_TryGetPicture_Svg_WidthIsCapped`: the pixel width of such a picture is limited by the style and by the
  total pixels.
- `ImageLibrary_TargetWidth_ExtremeProportions_KeepsTheAreaLimit`: for a picture of 10 by 2 million pixels the width is
  1 (what 8192 pixels in height allow), not the former minimum of 16, and an ordinary picture is limited by the style
  only.
- `ImageLibrary_TryGetPicture_Svg_PixelsFollowTheDpiOfTheStyle`: the pixels of such a picture are drawn at the
  resolution that the dots per inch of the style give for the placed width, whether or not that is the natural width.
- `ImageLibrary_TryGetPicture_WideSvg_IsADrawingAtItsNaturalSize` (`PrintMark-ImageLibrary-WideVectorPictures`): the SVG
  of the issue at four sizes, up to 46446 and 20000 units a side, is a drawing with no fallback, no note, and no
  problem, with the natural size kept (to one part in 8192 of the longer side where CanvasNet will not give it at its
  natural size), asked with no width and at 450 points.
- `ImageLibrary_TryGetPicture_SvgWithinTheSurfaceLimit_KeepsItsExactNaturalSize`: a picture within 8192 units has
  exactly its natural size, asked once of the renderer.
- `ImageLibrary_TryGetPicture_WideSvg_EveryFileAccess_IsADrawing`: the 12000 by 600 SVG is a drawing, and the same
  drawing twice, from a trusted scope, a contained scope with each link mode, memory alone, and memory over a scope.
- `ImageLibrary_TryGetPicture_WideDiagram_NoResolver_IsADrawing`: a diagram of 120 boxes (more than 8192 pixels wide) is
  a drawing in a library without a resolver.
- `ImageLibrary_TryGetPicture_WideSvg_RefusedByTheTranslator_PixelsAtThePlacedWidth`: for each size, asked with no width
  the picture is the size alone (neither image nor drawing) with the natural size and the reason, and asked with the
  placed width it has the natural size and the pixels of 450 points at 300 dpi (1875 pixels across; a tall picture at 40
  points: 167).
- `ImageLibrary_TryGetPicture_WideSvg_EveryFileAccess_PixelsWhenTheTranslatorRefuses`: the 46446 by 3870 picture is 1950
  pixels across at 468 points under every way of giving the files.
- `ImageLibrary_TryGetPicture_WideSvg_RefusedByTheTranslator_CapsAndNote`: the pixel width follows the dots per inch of
  the style, is limited by `max-pixel-width` and by 8192 pixels, and a lowered resolution has one note that names the
  pixels across, the dots per inch that come of it, the pixels that were asked for, and the limit; there is no note
  otherwise.
- `ImageLibrary_TryGetPicture_TallSvg_RefusedByTheTranslator_CappedByHeight`: a picture of 3870 by 46446 placed 4000
  points wide is 682 pixels across and about 8192 high, within 16 million pixels, with a note that the picture is tall.
- `ImageLibrary_TryGetPicture_WideSvg_RefusedByTheTranslator_SamePlacedWidthIsServedFromTheCache`: the pixels of a
  picture are drawn once for one placed width.
- `ImageLibrary_TryGetPicture_SizeLimitOfTheRenderer_IsAskedAgainAtAFraction`: a renderer that refuses the natural size
  (`size-limit`) is asked again at half, with the same drawing and the natural size twice the reduced one, and a `scale`
  of the picture is applied to the natural size and left out of the asks.
- `ImageLibrary_TryGetPicture_NaturalSizeBeyondTheBound_IsRefusedWithoutAdviceOnTheWidth`: a natural size of 20 million
  units is a `PM0025` problem that names the size and the bound and does not advise a smaller width or scale.
- `ImageLibrary_TryGetPicture_RendererRefusesEverySize_IsTheSameRefusal`: a renderer that refuses every size is asked at
  the natural size and at each of the ten divisors, none below 0.001, and gives the same refusal.
- `ImageLibrary_TryGetPicture_OrdinarySize_IsAskedForOnce`: a picture of an ordinary size is asked of the renderer once.
- `ImageLibrary_TargetWidth_WideAndTall_RespectsEveryLimit`: the width limit for a wide, a square, a tall, and an
  extreme picture is the smallest of the style, 8192 pixels, the width at which the height is 8192, and the width at
  which the area is 16 million pixels, and the height is from 1 to 8192 pixels whatever the proportions.
- `ImageLibrary_TargetSize_ExtremeProportions_IsABoundedBox` (`PrintMark-ImageLibrary-ExtremeProportions`): the pixel
  size of a picture one unit across and 10000, 1 million, or 8 million high is one pixel by 8192, of one 10000, 1
  million, or 8 million across and one high is the width of the style by one, one 2 across and 10000 high is one pixel
  by 5000, and the area never passes 16 million pixels.
- `ImageLibrary_TryGetPicture_ExtremeProportions_RefusedByTheTranslator_EveryFileAccess_PixelsInABoundedBox`: the SVG of
  the review (a pattern fill, which the translator refuses, one unit across and 10000 high), the same on its side, and
  the same at 1 million units, in a trusted scope, a contained scope with each link mode, memory alone, and memory over
  a scope: pixels with each side from 1 to 8192 (one by 8192 for a tall picture, one high for a wide one), the natural
  size kept, the reason given, and no problem.
- `ImageLibrary_TryGetPicture_ExtremeProportions_NoResolver_PixelsInABoundedBox`: the same four shapes written in the
  Markdown, in a library without a resolver.
- `ImageLibrary_TryGetPicture_ExtremeTallSvg_RefusedByTheTranslator_ReportsTheLoweredResolution`: a one unit wide,
  10000 high picture placed 40 points wide is one by 8192 pixels, with the one note of the limit of a side because the
  picture is tall.
- `ImageLibrary_TryGetPicture_ExtremeTallSvg_SamePixelsEveryTime`: the pixel size of the same extreme picture is the
  same in two libraries.
- `ImageLibrary_TryGetPicture_ExtremeTallSvg_NaturalSizeKeepsTheThinSide` (`PrintMark-ImageLibrary-ThinNaturalSize`):
  the natural size of the one by 10000 picture, which CanvasNet gives only at half its size, is exactly one by 10000
  (it was two by 10000, twice as broad as the picture is).
- `PictureRenderer_Options_WidthAndHeight_AreBothGivenAndTheSizingAttributesLeftOut`: the options of a render carry the
  width and the height that were given, and leave the `scale` out, and without a height they carry the width alone.
- `ImageLibrary_TryGetPicture_Raster_NotRedrawn`: a raster picture is the same for every placed width.
- `ImageLibrary_TryGetPicture_Diagram_DrawnWithoutScope`: Mermaid, PlantUML, and Vega-Lite sources are drawn as vector
  drawings without a file or resolver.
- `ImageLibrary_TryGetPicture_InvalidMermaid_DiagramRenderFailed`: an erroneous diagram is a diagram failure with the
  message of the renderer.
- `ImageLibrary_TryGetPicture_SvgFile_DrawingWithTheNaturalSizeOfThePixels`: an SVG file is a drawing with the natural
  size of its pixel drawing, the same for the natural size and for the placed size, with real text.
- `ImageLibrary_TryGetPicture_SvgWithWidthAndHeightOfOtherProportions_NaturalSizeIsTheDeclaredOne`: the SVG file of the
  issue (a width and height of 300 by 100 over a 100 by 100 view box with `preserveAspectRatio="none"`) is a drawing of
  300 by 100 with the fill stretched to 30..270 and the two strokes under the scale `3 0 0 1 0 0`;
  `ImageLibrary_TryGetPicture_SvgWithWidthAndHeightInAUnit_NaturalSizeIsInPixels` reads `px`, `pt`, `in`, `mm`, `cm`,
  `pc`, and a fraction at 96 to the inch;
  `ImageLibrary_TryGetPicture_SvgWithoutBothAbsoluteSizesOfOtherProportions_NaturalSizeIsWhatCanvasNetGives` keeps the
  size of CanvasNet for a width alone, a height alone, a percentage, a relative unit, no view box, the same proportions
  as the view box, a width of 0, a negative width, `auto`, and no width and height at all;
  `ImageLibrary_TryGetPicture_SvgWithWidthAndHeightAndASizingOption_TheOptionDecidesTheSize` keeps the size of the
  `size` and `scale` options; `ImageLibrary_TryGetPicture_SvgWithDeclaredSizeDrawnAsPixels_KeepsTheDeclaredNaturalSize`
  shows that a picture with a pattern, drawn as pixels, has the declared natural size and pixels of its proportions (3
  to 1).
- `ImageLibrary_TryGetPicture_SvgFile_ContainedScope_StillADrawing`: an SVG file read through a contained scope is a
  drawing (its bytes come through the scope, and nothing else is touched).
- `ImageLibrary_TryGetPicture_SvgFile_DesignViewStyle_MarkersAndLabelFilterAreADrawing`: an SVG in the style of the
  design views (markers, the label background filter, and middle-aligned text) is a drawing with no fallback.
- `ImageLibrary_TryGetPicture_SvgFile_NotesOfThePixelsOnlyWhenDrawnAsPixels`: the notes of the pixel drawing (text
  without its dominant baseline) are not reported for a drawing, whose text honors it, and are reported when the same
  text is drawn as pixels.
- `ImageLibrary_TryGetPicture_SvgFile_UnsupportedFeature_PixelsWithTheReason`: an SVG that cannot be a drawing is drawn
  as pixels at the same natural size with the reason.
- `ImageLibrary_TryGetPicture_SvgFile_MarkerThatUsesItself_IsAnErrorOfTheSource`: a marker that uses itself, which
  CanvasNet refuses too, is a problem of the source and not a fallback.
- `ImageLibrary_TryGetPicture_SvgFile_CorruptOrMissing_ProblemsAsBefore`: a file that is not SVG is not decodable and a
  missing file is not found, as before, and neither is a fallback.
- `ImageLibrary_TryGetPicture_SvgFile_Hostile_NeverThrows`: a document type declaration with entities, deep nesting, and
  huge numbers give a problem, a drawing, or pixels, never an exception.
- `ImageLibrary_TryGetPicture_DiagramCorpus_TrustedScope_DrawingWithTheNaturalSizeOfThePixels`: every kind of diagram
  that CanvasNet draws (the Mermaid, PlantUML, and Vega-Lite types of the corpus) is a drawing through a trusted scope,
  with text, and with exactly the natural size of its pixel drawing.
- `ImageLibrary_TryGetPicture_Mermaid_LabelsAreText`: the labels of a Mermaid diagram are the text of the drawing.
- `ImageLibrary_TryGetPicture_Mermaid_NotoSansIsMeasuredAndDrawnAsNotoSans`: a diagram in Noto Sans is laid out wider
  than the same diagram in Liberation Sans, and its labels are drawn with the real Noto Sans, so CanvasNet (which
  measures) and PrintMark (which draws) use the same font for a family.
- `ImageLibrary_TryGetPicture_Diagram_NoScope_IsADrawing`: with no resolver a diagram is a drawing (paths and text, no
  image, no fallback reason): the drawing is made in memory, whatever the file access.
- `ImageLibrary_TryGetPicture_Diagram_ContainedScope_IsADrawing`: a contained scope (within and block, two cases of one
  scenario) draws the diagram as a drawing with no reason, as a trusted one does
  (`PrintMark-ImageLibrary-ConfinedVector`).
- `ImageLibrary_TryGetPicture_Diagram_EveryScope_SameDrawing`: libraries with no resolver, a within scope, a block
  scope, and a trusted scope draw the same diagram as the same drawing (size, text, and no reason).
- `ImageLibrary_TryGetPicture_Diagram_RendererFailure_IsAProblemNotAnException`: a renderer that fails in a way other
  than a mistake in the diagram (an input or output failure of its own) is a diagram failure with its message, asked
  once, never an exception.
- `ImageLibrary_TryGetPicture_Diagram_RendererSourceError_ProblemWithoutPixelAttempt`: a mistake in the diagram that the
  renderer reports is a problem and the pixel route is not tried.
- `ImageLibrary_TryGetPicture_Diagram_ExportedSvgNotDrawable_PixelsWithTheReason`: SVG text of a diagram that cannot be
  drawn as vectors (a pattern, a character outside the fonts) is pixels with the reason.
- `ImageLibrary_TryGetPicture_Diagram_TooManyOperations_PixelsWithTheReason`: a drawing with more operations than the
  limit is pixels with the reason.
- `ImageLibrary_TryGetPicture_Diagram_SameTextTwice_ExportedOnce`: the same diagram text is rendered once however often
  it is asked for, and from however many Markdown files in one folder.
- `ImageLibrary_TryGetPicture_MathMl_AlwaysPixelsNoExportNoReason`: a MathML equation is always pixels, without a vector
  rendering and without a reason.
- `ImageLibrary_TryGetPicture_Diagram_Mistake_SameProblemAsThePixelRouteNoScratchPath`: a mistake in a diagram through
  the vector route is the same problem (code and message) as through the pixel route, with no folder in the message.
- `PictureRenderer_Vector_Diagram_SvgWithTextAndPathsAndTheNaturalSize`: the real rendering is SVG text with real text
  and paths, no image, the natural size of the pixels, and the notes, given only a resolver that refuses everything.
- `PictureRenderer_Vector_SameSourceTwiceAndInParallel_SameText`: the rendering is the same text every time, also from
  several threads at once.
- `PictureRenderer_Options_GiveTheResolverAndNoFolderOrFileAccessPolicy`: the options of every render of CanvasNet hold
  the resolver and no folder and no file access policy of the library (the combination that CanvasNet refuses), so a
  picture can only read what the resolver gives.
- `PictureRenderer_ProblemOf_MistakeInTheDiagram_ProblemWithLocation`: a diagram with a mistake is a source problem with
  a location and no folder of the machine in the message.
- `ImageLibrary_TryGetPicture_MissingFile_ImageNotFound`: a missing file is reported as not found with the places that
  were looked in.
- `ImageLibrary_TryGetPicture_NoScope_ImageNotFound`: a library without a resolver says why it cannot read a file.
- `ImageLibrary_TryGetPicture_OutsideRoot_Refused`: a file outside the roots of the scope is refused and not read.
- `ImageLibrary_TryGetPicture_UnreadableCandidate_FallsBackToTheNextPlace` and
  `ImageLibrary_TryGetPicture_OnlyUnreadableCandidate_ReportsCannotBeRead`: a copy next to the Markdown file that is
  locked (exists but fails to be read, made with a resolver double) does not stop the search, so the copy in the
  resource folder is found; when no place can be read the problem says that the file cannot be read, not that it was not
  found.
- `ImageLibrary_TryGetPicture_CorruptFile_NoCrashAndProblem`: a file that is not an image of its kind is reported as not
  decodable.
- `ImageLibrary_TryGetPicture_UnsupportedExtension_NotDecodable`: an unsupported extension is reported without needing
  the file.
- `ImageLibrary_TryGetPicture_Lookup_MarkdownFolderThenResourcePathThenAsWritten`: the order of the places that are
  searched, through a scope.
- `ImageLibrary_TryGetPicture_SameSourceTwice_Cached`: a picture is drawn once however often it is asked for.
- `ImageLibrary_TryGetPicture_FileAddedLater_StillMissing`: a problem is remembered, so a missing file is looked for
  once.
- `ImageLibrary_None_EachCall_IsAnIndependentLibraryThatConcurrentCompilationsMayUse`: two calls give two instances, and
  eight threads that each use their own no-resolver library all draw a diagram without a failure.
- `ImageLibrary_ForCompilation_StartsWithTheLayerImagesAndKeepsFiguresApart` (in
  `Layout/ImageLibraryCompilationCopyTests.cs`): the library that a compilation of a loaded project gets from the
  library of the project has the layer images (and the reason that one is missing) that were read at load without
  reading the files again; a figure is read once by each library that is asked for it, so what one compilation reads is
  neither in the library of the project nor in another compilation's (a counting resolver proves the reads).
- `ImageLibrary_ForCompilation_ManyThreadsEachWithItsOwnLibrary_GetTheSamePictures`: thirty-two threads that each take
  their own library from one library of a project draw a picture, a vector SVG, a pattern SVG as pixels, and a diagram
  as a vector drawing through a trusted scope, and every thread gets the same four pictures with no exception.

##### The picture options (`Layout/ImageLibraryPictureOptionsTests.cs`)

The files are a chart with a parameter (two bars, one with `param-cutoff=4`), a Mermaid diagram, an SVG file, an
equation, a PDF page, a model, and a PNG file, given under a trusted scope, a contained scope (within and block),
memory, and memory over a contained scope.

- `ImageLibrary_TryGetPicture_ChartParameter_ChangesTheDrawingUnderEveryFileAccess` (the repro of the issue): the chart
  draws two bars, and one bar with the attribute `param-cutoff=4` and with the fragment `param.cutoff=4`, with no
  problem and no fallback, under each way of giving the library its files.
- `ImageLibrary_TryGetPicture_MermaidTheme_ChangesTheColorsUnderEveryFileAccess` and
  `ImageLibrary_TryGetPicture_MermaidThemeThatDoesNotExist_IsPM0025`: `theme=dark` changes the colors of the drawing as
  an attribute and as a fragment, the same way, and a theme that does not exist is not decodable (`PM0025`).
- `ImageLibrary_TryGetPicture_Scale_ChangesTheNaturalSizeOfEveryKind`,
  `ImageLibrary_TryGetPicture_MathMl_Scale_ChangesTheNaturalSize`, and
  `ImageLibrary_TryGetPicture_Size_IsTheNaturalSizeOfEveryKind`: a scale of 0.5 and 2 halves and doubles the natural
  size, and `size=200x100` is the natural size, for a chart, a diagram, an SVG file, a PDF page, a model, and a PNG
  file, each under the ways of giving the library its files, with the kind of picture (drawing or image) unchanged and
  no problem; an equation is made smaller and larger.
- `ImageLibrary_TryGetPicture_PixelKindWithScaleOrSize_DrawnAgainAtThePlacedWidth`: a page with a scale, a size (wide
  and tall), or a scale and a background, placed at another width, is drawn again at the width that the style gives with
  no conflict of CanvasNet and with the proportions of the natural picture or of the box.
- `ImageLibrary_TryGetPicture_Background_IsPaintedBehindTheVectorDrawing`: `background=red` is the first operation of
  the drawing of an SVG file (painted by the unit), of a Mermaid diagram, a chart, and an equation (painted by
  CanvasNet), in the color and over the whole picture with the natural size unchanged; a color with an alpha part keeps
  the alpha, and `transparent` paints nothing.
- `ImageLibrary_TryGetPicture_SvgFile_ScaleAndSize_FitTheDrawing`: the rectangle of an SVG file of 100 by 50 is 200 by
  100 with a scale of 2, and in a size of 300 by 300 it is as wide as the box and centered (the exact coordinates).
- `ImageLibrary_TryGetPicture_Background_OnPixels_IsAppliedByCanvasNet` and
  `ImageLibrary_TryGetPicture_PngWithScale_StaysTheFileAtTheScaledSize`: a background on a page, a model, and a PNG file
  is applied by CanvasNet (pixels with no problem and the same natural size), and a PNG file with only a scale is
  still the file, placed at the scaled size.
- `ImageLibrary_TryGetPicture_UnusableValues_ArePM0025`: a size together with a scale (for a diagram, an SVG file, a PDF
  page, and a PNG file that would otherwise pass through), a scale that is not a number or is zero or negative, a size
  that is not two numbers, and a color that is not CSS are not decodable (`PM0025`), never silently dropped.
- `ImageLibrary_TryGetPicture_ParameterThatTheKindDoesNotUse_IsPM0044AndStillDrawn` and
  `ImageLibrary_TryGetPicture_ParametersThatTheKindUses_AreNotReported`: a theme on a page, a PNG file, an SVG file, a
  chart, and an equation, a page on a diagram and on a PNG file, a parameter that a chart does not declare, an unknown
  parameter of a fragment, and a parameter given twice are one warning of the picture with the code `PM0044` that
  names the parameter, and the picture is drawn; what a kind uses (the view and a variable of a model, a page, a scale)
  is not reported.
- `ImageLibrary_TryGetPicture_OptionsOfOneFile_AreTwoPicturesAndOneSetIsOne` and
  `PictureOptions_KeyOf_NormalizesOrderCaseAndRepeats`: two sets of options of one file are two pictures, the same set
  in another order or with other letter case of the fixed names is the same picture, a repeated option counts once, and
  the case of the name of a variable is kept.
- `PictureOptions_Read_ReadsTheThreeOptionsAndMarksInvalidValues`: the factor, the size, and the color are read, a later
  option wins, and a value that cannot be read is marked.
- `ImageLibrary_TryGetPicture_PdfPageDpi_SetsThePixelsAndNotThePlacedSize`,
  `ImageLibrary_TryGetPicture_PdfPageDpi_SameAsStyleChangesNothingAndLastWins`, and
  `ImageLibrary_TryGetPicture_SlideDpi_SetsThePixelsAndIsDeterministic` (`PrintMark-ImageLibrary-PictureDpi`): `dpi` of
  36, 96, 150.5, 192, and 1200 gives 2 times the dpi pixels across a page placed 2 inches wide, with the natural size
  of the picture without it, a `dpi` equal to the one of the style draws what none draws, the last of two wins, and a
  slide takes it and is drawn the same by two libraries.
- `ImageLibrary_TryGetPicture_VisioDpi_SetsThePixelsAndNotTheSizeAndIsDeterministic`
  (`PrintMark-ImageLibrary-PictureDpi`, a theory of a `.vsdx` and a `.vsdm` file): the 4 by 3 inch Visio page placed
  4 inches wide is 384 by 288 pixels at `dpi=96` and 768 by 576 at `dpi=192` in one library (two pictures, not the
  remembered one), has the natural size of the page without the option, reports nothing, and is drawn the same by a
  second library.
- `PictureOptions_Read_ReadsDpiWithinBoundsAndNeverGivesItToCanvasNet` and
  `PictureRef_TryReadDpi_AcceptsOnlyNumbersFrom36To1200`: `dpi` is read as written (a point is the decimal separator),
  35, 1201, 0, a negative value, a word, NaN, Infinity, and a comma are not accepted, it is taken out of the attributes
  that CanvasNet is given for a PDF, slide, or Visio page, and two dpi values are two pictures.
- `ImageLibrary_TryGetPicture_InlineDiagram_OptionsAppliedWithoutAnyFile`: a diagram written in the Markdown takes the
  options with no resolver.

##### The resolver is the whole file policy

- `ImageLibrary_PictureResolver_DecidesWhichFileAPictureMayLoad`: a picture that names a file (the image of an SVG, the
  data file of a chart, the include of a PlantUML diagram) reads it through a resolver that holds it (the control that
  proves the check can see the file), and is refused when the resolver refuses everything: the image of the SVG is not
  drawn, and the data file and the included file are refused, so the library relies on nothing but the resolver (no
  folder and no file access policy).
- `ImageLibrary_TryGetPicture_SvgNamingAFileOutsideTheRoots_NeverDrawsTheFile` (in
  `Layout/ImageLibraryFileAccessTests.cs`): an SVG file of the scope that names a real, readable file outside the roots
  (by absolute path, `xlink:href`, `file:` reference, `..`, a nested SVG, or `use`) is a picture (pixels when the
  reference stays in the SVG and the translator refuses it, a drawing when CanvasNet left the refused element out) with
  a scope that confines file access (within and block), and the PDF file made from it has no pixel of the unique color
  of the file, and the refusal is reported with its reason. The `OutsideSentinel` helper makes the real files in a
  folder of their own, next to the folder of the scope, and counts pixels of a color in every stream of a PDF file. A
  trusted scope reads such a file (that is what a trusted scope means), which the compiler tests show.
- `ImageLibrary_TryGetPicture_PicturesInsideTheRoots_AreDrawnAndSoAreTheirLinks`: the positive control: a picture file
  inside the roots and an SVG that draws the color itself are drawn (the count is above zero, so the check sees a drawn
  file), and a file that an SVG names inside the roots is read through the resolver and drawn too, in every kind of
  scope that has files: the scope decides, and what it allows is read.
- `ImageLibrary_TryGetPicture_DiagramNamingAFileOutsideTheRoots_IsRefusedAndNeverRead`: a Vega-Lite chart whose data
  file, and a PlantUML diagram whose included file, is a real, readable file outside the roots is a problem (`PM0026`
  code) and no picture, with no resolver and with a scope that confines file access, for the text of a diagram and for a
  file of the scope, and the unique text of the file is not in the message.
- `ImageLibrary_TryGetPicture_PlantUmlIncludeAsFileUri_NeverReadsTheFile`: an include written as a `file:` reference is
  not taken as a path by PlantUML; whether the diagram is drawn or refused it has nothing of the file (no pixel of the
  color that the file sets and no path with it).
- `ImageLibrary_TryGetPicture_DiagramWithItsOwnContent_IsDrawn`: the same diagrams with their data inline are drawn in
  every kind of scope (always a drawing), so that the refusals above are the file access.
- `ImageLibrary_TryGetPicture_ChartDataNextToTheChart_IsLoadedAndDrawn`: a chart whose data is a CSV file next to it
  (next to the Markdown file for a fence, in the subfolder of the chart for a file) is a drawing with the labels of the
  file under a trusted scope and under a scope that confines file access (within and block).
- `ImageLibrary_TryGetPicture_IdenticalChartFencesInTwoFolders_EachReadItsOwnData`: two identical fenced charts naming
  `data.csv` in the Markdown files of two folders, each with a CSV of its own, draw the labels of their own folder (the
  remembered source, data files, and picture are keyed by the folder), a third folder without the file is a problem
  that does not inherit the picture of another folder, and the first folder still draws its own labels afterwards.
- `ImageLibrary_TryGetPicture_ChartDataOutsideTheRoots_RefusedWhenConfinedAndLoadedWhenTrusted`: a chart whose data file
  is outside the roots (by absolute path, or through `..`) is drawn with the unique text of the file under a trusted
  scope, and under a scope that confines file access (within and block) or no scope is a `PM0026` problem whose message
  names the confinement (and not a missing base directory) and has none of the file.
- `ImageLibrary_TryGetPicture_ChartDataOnThePixelRoute_ApprovedFileIsLoaded`: with a renderer that gives SVG that cannot
  be drawn as vectors, the chart is drawn into pixels from the data file that the scope approved (trusted, within, and
  block), which it cannot be without the file.
- `ImageLibrary_TryGetPicture_ChartDataThroughALinkOutOfTheRoots_RefusedWhenConfinedAndLoadedWhenFollowing`: a junction
  (a symbolic link off Windows) to a folder outside the root, a symbolic link to a file outside it, and a hard link to a
  file outside it (the symbolic link cases are skipped on a machine that cannot make it, and a failure when the run
  requires it, `FILESCOPE_REQUIRE_LINKS=1`) give a data file that within and block refuse with a message that names the
  confinement and has none of the file, and that a trusted scope loads: the decision is on the file that is opened, not
  on the written path. The race between the check and the open is the guarantee of the file scope (it opens the file and
  decides on the open handle), which the file scope verifies; no test of this library races a link.
- `ImageLibrary_TryGetPicture_ChartDataThroughALinkInsideTheRoots_FollowedByWithinRefusedByBlock`: a junction inside the
  root to a folder inside it is followed by within and refused by block, and the file reached without the link is
  loaded by both.
- `ImageLibrary_TryGetPicture_ChartDataRefused_IsPM0026AndStrictMakesItAnError`: a refused data file is a Warning
  `PM0026` that names the confinement, and `ApplyStrictToLayout` makes it an Error.

##### Files held in memory, the search order, the limits, and the overlay (`Layout/ImageLibraryResourceTests.cs`)

- `ImageLibrary_PictureSearch_Memory_ReferrerFolderThenResourceFolderThenAsWritten`: in a resolver that holds the files
  in memory a picture is found next to the Markdown file first, then in the resource folders in order, then as written,
  and a file that is in none of them is a miss that names where it was looked for.
- `ImageLibrary_PictureSearch_RefusalStopsTheSearchAndGivesItsReason`: a refusal of the path that the author wrote (the
  first place, outside the roots) ends the search and is the reason, even when a later place has the picture: another
  folder does not work around it.
- `ImageLibrary_PictureSearch_MissingPictureUnderContainedScope_IsNotFoundAsWithoutConfinement`
  (`PrintMark-ImageLibrary-SearchRefusal`): with a Markdown file in `docs`, the only root, a picture `nope.png` that is
  nowhere is "was not found (looked next to the Markdown file, in the resource path, and as written)" with the same
  words as without a scope that confines, because the last place, `nope.png` against the base folder, lies outside the
  roots and was never looked at (#104).
- `ImageLibrary_PictureSearch_ExistingPictureOutsideTheRoots_IsRefusedWithTheHintOnce`
  (`PrintMark-ImageLibrary-SearchRefusal`): a picture that exists beside the root and is named by `../secret.png` is
  refused with "outside the allowed roots", and the sentence of the fix ("add a folder that contains it to the allowed
  roots") is in the message once, not twice (#104).
- `ImageLibrary_PictureSearch_NoResolver_NamesTheMissingResolver`: a library with no resolver says that there is none,
  and what to do about it.
- `ImageLibrary_LayerResolver_ServesTheImagesOfLayersAndNeverThePicturesOfTheDocument`: with a layer resolver that holds
  a theme picture over a content resolver, the images of layers read the theme picture and the content picture, also
  with no content resolver at all, while a figure that names the theme picture is refused (PM0024) and a library without
  the layer resolver does not find the theme picture.
- `ImageLibrary_Overlay_MemoryOnTop_AbsolutePathReachesTheLowerScope` (a theory of a trusted and a contained scope below
  memory): a path that memory does not hold and that is absolute reaches the scope below, which a trusted scope reads
  and a scope that confines file access refuses with the reason of its roots, and the files that memory holds win over
  the scope.
- `ImageLibrary_Overlay_MemoryOnTop_ParentPathReachesTheLowerScope`: a path through the parent folder also reaches the
  scope below memory and is read by a trusted scope.
- `ImageLibrary_Overlay_ScopeOnTop_RefusalIsFinalAndMemoryIsNeverAsked`: with the scope on top the refusal of an
  absolute path is final and memory (a recording resolver) is never asked.
- `ImageLibrary_ResourceLimits_PictureOverTheSizeLimit_IsRefusedAsTooLarge`: a picture over the size limit is refused
  with a reason that says it is too large.
- `ImageLibrary_ResourceLimits_TooManyPictures_TheNextOneIsRefused`: the limit on the number of resources counts the
  distinct pictures of a library and refuses the next one.
- `ImageLibrary_DiagramFiles_ChartInMemory_DataFileRelativeToTheChart`: a chart that is a file in memory reads its data
  file through the resolver relative to the folder of the chart, with no file on disk.
- `ImageLibrary_DiagramFiles_InlineChartInMemory_DataFileRelativeToTheMarkdownFolder`: a chart written in the Markdown
  reads its data file relative to the folder of the Markdown file, and two Markdown files in different folders with the
  same chart text each get their own data (the picture is cached by the folder as well as by the text).
- `ImageLibrary_DiagramFiles_InlineChartInRootedMarkdown_DataFileNextToTheMarkdown`: a chart written in a Markdown file
  whose name is a rooted path reads its data file next to that file through a trusted scope.
- `ImageLibrary_DiagramFiles_SvgInMemory_LinksAreReadRelativeToTheSvg`: an SVG file in memory that links to an image and
  to a nested SVG has both read through the resolver, relative to the folder of the SVG, and the picture is drawn with
  them.
- `ImageLibrary_DiagramFiles_SvgLinkRefused_IsALinkProblemAndThePictureIsDrawn`: a file that an SVG names and the
  resolver refuses is a link problem (the figure reports it as the warning `PM0024`) and the picture is still drawn.
- `ImageLibrary_TryGet_LayerImageInMemory_FoundAsWrittenThenInTheResourceFolders`: the image of a layer is found in
  memory as written and then in the resource folders.
- `ImageLibrary_InMemoryLibrary_DrawsEveryKindWithNoFile`: a library over memory draws a diagram, a chart with its data
  file, an SVG with a link, and a raster picture with the file system never asked, and the drawings are the same as
  through a scope over the same files.
- `ImageLibrary_TryGetPicture_PixelKind_PixelsWithoutReasonUnderEveryFileAccess` (a theory of five kinds under five ways
  of giving the library its files): a PDF page, a slide, a Visio page (vsdx and vsdm), and a model are drawn as an image
  at the natural size of the page with no fallback reason and no problem, under a trusted scope, a scope that confines
  file access (within and block), files held in memory, and memory over a scope.
- `ImageLibrary_TryGetPicture_PixelKind_PlacedWidth_DrawnAtThePlacedResolution` and
  `ImageLibrary_TryGetPicture_PixelKind_PlacedVeryWide_HonorsThePixelLimits`: a page is drawn again at the width that
  the figure style gives for the placed size, and a page placed absurdly wide is drawn at most 8192 pixels wide and
  within 16 million pixels.
- `ImageLibrary_TryGetPicture_Visio_FragmentAndAttributes_ChooseThePage`,
  `ImageLibrary_TryGetPicture_SameFileTwoPages_TwoPictures`, `ImageLibrary_TryGetPicture_Pptx_SecondSlide_Accepted`, and
  `ImageLibrary_TryGetPicture_Scad_ViewByFragmentAndAttribute_Accepted`: the fragment (with and without the `#`) and the
  attributes choose the page, slide, or view alike, the fragment wins, no fragment is the first page, and each choice is
  a picture of its own that is remembered.
- `ImageLibrary_TryGetPicture_PageOrSlideOutOfRange_IsPM0025`, `ImageLibrary_TryGetPicture_InvalidFragment_IsPM0025`,
  and `ImageLibrary_TryGetPicture_UnsupportedExtension_NotDecodable`: a page or slide that the file lacks, a value that
  cannot be used (worded for a picture), and an extension that CanvasNet does not draw (listing the extensions that it
  does) are `PM0025`.
- `ImageLibrary_TryGetPicture_UnknownParameter_WarningAndStillDrawn`: a parameter that the kind does not use is a
  `PM0044` problem of the picture, which is still drawn.
- `ImageLibrary_TryGetPicture_MathMl_VectorDrawingWithoutReason`,
  `ImageLibrary_TryGetPicture_MathMl_DisplayFragment_VectorDrawing`, and
  `ImageLibrary_TryGetPicture_Diagram_AttributesAreReadAndPartOfTheKey`: an equation is a vector drawing with no reason,
  the fragment `display=block` is accepted, and the attributes of a diagram are part of its key.
- `ImageLibrary_TryGetPicture_PdfWithoutAResolver_NotFound`: a library with no files reports a page as not found.
- `ImageLibrary_TryGetPicture_Composition_LinkedPdfPage_ReadThroughTheResolver` and
  `ImageLibrary_TryGetPicture_Composition_LinkedPngAndPdfPage_DrawingWithTwoImages` (theories of five ways of giving the
  files): an SVG that links a PDF page (and a PNG file) has the files read through the resolver, is one vector drawing
  that holds one image for each link (no pixels, no reason, no refused link).
- `ImageLibrary_TryGetPicture_SvgWithStyleClipUseGradientAndImages_EveryFileAccess_IsADrawing` (a theory of five ways of
  giving the files, `PrintMark-ImageLibrary-SvgFeatures`): an SVG file with a style sheet, a clip path, `use`, a linear
  and a radial gradient, and PNG and JPEG data addresses is a drawing under every way, with a gradient on two shapes, a
  clip, three images, the text of its label, no fallback reason, and no problem. The same file and compositions are
  compiled through the public compiler in `PrintMarkCompilerSvgFeatureTests.cs` (system tests, linked as evidence of the
  same requirements): the SVG file is a vector drawing (two `sh`, three `Do`, a clip, selectable text, no `PM0038`) with
  no resolver (the file is reported as not found), a trusted scope, a scope that follows links or blocks them, files in
  memory, and memory over a scope, with the same bytes on every run and in every way; the PDF/A-3 files of every level
  and their accessibility checks have no finding (the gradient with a stop opacity and the image with an alpha channel
  are in the file as soft masks); a composition that links a PNG and a page of a PDF file has both read through the
  resolver and is a drawing with two images and a shading; the same links outside the roots of a confining scope are
  never opened (the sentinel color is not in the file, a recording resolver sees only refused accesses) and are reported
  as `PM0024`, while a trusted scope reads and draws them; and an image that names a file that is not embedded is the
  one thing that still gives `PM0038`, with the missing file reported as well.
- `ImageLibrary_TryGetPicture_FilterOnAShape_DrawingWithTheElementAsAnImage`,
  `ImageLibrary_TryGetPicture_FilterOnAShape_RestOfThePictureStaysVector`,
  `ImageLibrary_TryGetPicture_FilterOnAShape_ImageHasAnAlphaChannel`,
  `ImageLibrary_TryGetPicture_FilterOnAShape_ReadsNoFileBeyondThePicture`, and
  `ImageLibrary_TryGetPicture_FilterThatCannotBeDrawn_WholePictureIsPixelsAndNoNoteOfTheElementsBefore`
  (`PrintMark-ImageLibrary-ElementRaster`, in `Layout/ImageLibraryElementRasterTests.cs`, with the real CanvasNet): the
  file of the issue with a drop shadow on a rounded rectangle is a drawing of one image (768 by 240 pixels, over the
  region of 192 by 60 units at (4, 5)) with no fallback reason and one note that names the element and says it is the
  element only; the shapes and text around the element stay paths and text; the image has an alpha channel (a
  transparent background); the resolver sees no access but the one to the SVG file itself; and a picture that has a good
  filtered element and one whose filter is not defined is pixels as a whole with the reason and no note about the
  element that would have been an image.
- `ImageLibrary_TryGetPicture_Composition_LinkOutsideTheRoots_NeverReadWhenConfined` and
  `ImageLibrary_TryGetPicture_ScadIncludeOutsideTheRoots_NeverReadWhenConfined`: an SVG that links a page, a slide, or a
  Visio page outside the roots (by an absolute path, a `file:` reference, or through `..`), and a model that includes a
  file outside the roots, never get the file opened under `within` and `block` (a recording resolver sees a refused
  access and no allowed access to it) and the link is a `PM0024` problem, while a trusted scope reads it.

##### Cancellation (`Layout/ImageLibraryCancellationTests.cs`)

The tests use the real CanvasNet where the point is that it stops (a Mermaid diagram and a TeX equation) and the test
seam of the library for the renderer (`VectorRenderer`, which records the options of each render and cancels the token
on its first call) where the point is what the library passes on and when it checks. The trigger is a token that is
cancelled up front or by the double itself; no timer is used.

- `ImageLibrary_TryGetPicture_CancelledInsideCanvasNet_ThrowsAndIsNotAProblem`
  (`PrintMark-ImageLibrary-Cancellation-NotAProblem`): a real Mermaid diagram with a cancelled token ends with an
  `OperationCanceledException`, not with a `PM0026` problem of the diagram, which a catch for the failures of the
  renderer would have made of it.
- `ImageLibrary_TryGetPicture_CancelledBetweenDiagrams_DrawsNoMoreAndHandsTheTokenToTheRenderer`
  (`PrintMark-ImageLibrary-Cancellation-CanvasNetToken`, `-BeforeEachPicture`): the token of the library is the token
  in the options of every render, and once the first diagram has cancelled it the second is not drawn (the renderer ran
  once).
- `ImageLibrary_TryGetPicture_AfterACancelledDraw_DrawsAgainAndCachesNothingOfTheAbortedAttempt`
  (`PrintMark-ImageLibrary-Cancellation-KeepsNothing`): the same diagram, asked for again with a live token, is drawn
  (the renderer ran again), not answered from a cache entry of the aborted attempt.
- `ImageLibrary_TryGet_CancelledToken_ThrowsWithoutReadingAFile`
  (`PrintMark-ImageLibrary-Cancellation-BeforeEachPicture`): a library with a cancelled token reads no file for an image
  and ends with the cancellation, not with the reason that the image cannot be used.
- `ImageLibrary_ForCompilation_TakesTheTokenOfTheCompilation` (`PrintMark-ImageLibrary-Cancellation-PerCompilation`):
  the library of a compilation has the token of that compilation (a cancelled one refuses a picture) while the library
  of the project is not affected.
- `PictureRenderer_Options_CarryTheTokenOfTheRequest` (`PrintMark-ImageLibrary-Cancellation-CanvasNetToken`): the
  options of every render carry the token of the request, which is how CanvasNet is told to stop.
- `ImageLibrary_DecodeEmbedded_CancelledToken_ThrowsWhereALiveTokenDecodes`
  (`PrintMark-ImageLibrary-Cancellation-EmbeddedImages`): a PNG with an alpha channel, which CanvasNet decodes to
  pixels, is decoded with a live token and throws an `OperationCanceledException` (not a reason) with a cancelled one.
- `ImageLibrary_TryGetPicture_CancelledBeforeAnEmbeddedImageIsDecoded_ThrowsInsteadOfDrawing`
  (`PrintMark-ImageLibrary-Cancellation-EmbeddedImages`; for a PNG with an alpha channel and an interlaced PNG): an SVG
  that embeds the PNG, drawn through a renderer double that cancels the token of the library as soon as it has returned
  the SVG text, so the cancel lands after the check at the entry of `TryGetPicture` and before the translator reaches
  the embedded image. The call throws the cancellation after one render (never a drawing and never a problem), where the
  same SVG with a live token is a vector drawing that holds the decoded image. A library that did not give its token to
  the translation, or a translator that did not give it to the decoding, would draw the picture, and the test fails.
