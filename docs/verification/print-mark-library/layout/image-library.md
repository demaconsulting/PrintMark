### ImageLibrary Verification

This document describes the unit-level verification strategy for the `ImageLibrary` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/ImageLibraryPictureTests.cs` that create a library over a scratch
directory (a `ScratchDirectory` of the FileScope shared package, whose scope is the real file scope), write small image
files and diagram sources into it (the generators of `TestImages.cs` make valid and damaged PNG files of every kind the
unit distinguishes, a plain JPEG, and an SVG), ask for pictures, and assert on the picture (size in pixels, alpha,
vector flag, identity for the cache) or on the problem (code and message). CanvasNet and PdfKit are used for real
because the unit exists to route between them: the tests prove which route a file takes by its outcome (embedded
unchanged or decoded). A library without a scope (`ImageLibrary.None`) proves the cases without files. Nothing is
mocked.

#### Test Environment

The tests need the CanvasNet and PdfKit packages that the test project already references, and write files only into
scratch directories that they delete.

#### Acceptance Criteria

All scenarios below pass on every target framework. An exception for a bad file, a file read outside the scope, a
picture drawn twice for the same source and width, a vector picture at a resolution that differs from the wanted one by
more than ten percent, a missing report code or reason, or a raster picture that is redrawn is a failure.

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
- `ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth`: an SVG is drawn at its natural size and again at the
  resolution of the placed width.
- `ImageLibrary_TryGetPicture_Svg_WidthIsCapped`: the pixel width is limited by the style and by the total pixels.
- `ImageLibrary_TargetWidth_ExtremeProportions_KeepsTheAreaLimit`: for a picture of 10 by 2 million pixels the width is
  9 (what the limit of 16 million pixels allows), not the former minimum of 16, and an ordinary picture is limited by
  the style only.
- `ImageLibrary_TryGetPicture_Svg_CloseResolutionKept_DpiFromStyle`: a drawing within ten percent is kept and the dots
  per inch of the style are used.
- `ImageLibrary_TryGetPicture_Raster_NotRedrawn`: a raster picture is the same for every placed width.
- `ImageLibrary_TryGetPicture_Diagram_DrawnWithoutScope`: Mermaid, PlantUML, and Vega-Lite sources are drawn without a
  file or scope.
- `ImageLibrary_TryGetPicture_InvalidMermaid_DiagramRenderFailed`: an erroneous diagram is a diagram failure with the
  message of the renderer.
- `ImageLibrary_TryGetPicture_MissingFile_ImageNotFound`: a missing file is reported as not found with the places that
  were looked in.
- `ImageLibrary_TryGetPicture_NoScope_ImageNotFound`: a library without a scope says why it cannot read a file.
- `ImageLibrary_TryGetPicture_OutsideRoot_Refused`: a file outside the roots of the scope is refused and not read.
- `ImageLibrary_TryGetPicture_UnreadableCandidate_FallsBackToTheNextPlace` and
  `ImageLibrary_TryGetPicture_OnlyUnreadableCandidate_ReportsCannotBeRead`: a copy next to the Markdown file that is
  locked (exists but cannot be read) does not stop the search, so the copy in the resource folder is found; when no
  place can be read the problem says that the file cannot be read, not that it was not found.
- `ImageLibrary_TryGetPicture_CorruptFile_NoCrashAndProblem`: a file that is not an image of its kind is reported as not
  decodable.
- `ImageLibrary_TryGetPicture_UnsupportedExtension_NotDecodable`: an unsupported extension is reported without needing
  the file.
- `ImageLibrary_TryGetPicture_Lookup_MarkdownFolderThenResourcePathThenAsWritten`: the order of the places that are
  searched.
- `ImageLibrary_TryGetPicture_SameSourceTwice_Cached`: a picture is drawn once however often it is asked for.
- `ImageLibrary_TryGetPicture_FileAddedLater_StillMissing`: a problem is remembered, so a missing file is looked for
  once.
- `ImageLibrary_None_EachCall_IsAnIndependentLibraryThatConcurrentCompilationsMayUse`: two calls give two instances, and
  eight threads that each use their own no-scope library all draw a diagram without a failure.
