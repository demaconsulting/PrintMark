### ImageLibrary Verification

This document describes the unit-level verification strategy for the `ImageLibrary` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/ImageLibraryPictureTests.cs` (the raster pictures, the lookup, the
problems, and the pictures drawn as pixels), `Layout/ImageLibraryVectorTests.cs` (the vector drawings and their
fallbacks), `Layout/ImageLibraryFileAccessTests.cs` (the files that a picture names, with real files with unique content
in a folder outside the roots of the scope), and `Layout/ImageLibraryCompilationCopyTests.cs` (the library of a
compilation of a loaded project) that create a library over a scratch directory (a `ScratchDirectory` of the FileScope
shared package, whose scope is the real file scope), write small image files and diagram sources into it (the generators
of `TestImages.cs` make valid and damaged PNG files of every kind the unit distinguishes, a plain JPEG, and an SVG), ask
for pictures, and assert on the picture (size in pixels, alpha, vector flag, drawing or image, fallback reason, identity
for the cache) or on the problem (code and message). CanvasNet and PdfKit are used for real because the unit exists to
route between them: the tests prove which route a file takes by its outcome (embedded unchanged, decoded, or drawn as a
vector drawing). A library without a scope (`ImageLibrary.None`) proves the cases without files. The vector tests use
the real export of CanvasNet through a real scratch folder for every kind of scope: a trusted scope, a contained scope
(`Scope.Contained`, within and block), and no scope. The one thing that cannot be had on demand, a scratch folder that
fails or an export that gives a picture that cannot be drawn, is made with the internal constructor that takes the
exporter (a function that returns the result of an export); the tests of `CanvasNetSvgExport` call the real route. The
folder of the export is deleted by the unit and its name is random, so the tests prove that it is nowhere in a message
instead of looking for it. Nothing else is mocked.

#### Test Environment

The tests need the CanvasNet and PdfKit packages that the test project already references, and write files only into
scratch directories that they delete. The tests of a diagram with a trusted scope make a private scratch folder of their
own through the unit under test (about half a second for each distinct diagram).

#### Acceptance Criteria

All scenarios below pass on every target framework. An exception for a bad file, a file read outside the scope, a
picture drawn twice for the same source and width, a diagram exported twice for the same text, a vector picture drawn
as pixels at a resolution that differs from the wanted one by more than ten percent, a missing report code or reason,
a raster picture that is redrawn, a vector drawing whose natural size differs from the size of the pixel drawing of the
same picture, a diagram that touches a file when the scope is missing or confines file access, a message that holds the
name of the scratch folder, a picture that is drawn in part, a picture that is lost because it cannot be a drawing, a
file that a picture names (outside the roots of the scope, or inside them) that is read or drawn, or a cache that a
compilation of a loaded project shares with another is a failure.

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
- `ImageLibrary_TryGetPicture_Svg_DrawnAtResolutionOfPlacedWidth`: an SVG that cannot be a drawing (it has a gradient,
  which the vector drawing refuses) is drawn as pixels at its natural size and again at the resolution of the placed
  width.
- `ImageLibrary_TryGetPicture_Svg_WidthIsCapped`: the pixel width of such a picture is limited by the style and by the
  total pixels.
- `ImageLibrary_TargetWidth_ExtremeProportions_KeepsTheAreaLimit`: for a picture of 10 by 2 million pixels the width is
  9 (what the limit of 16 million pixels allows), not the former minimum of 16, and an ordinary picture is limited by
  the style only.
- `ImageLibrary_TryGetPicture_Svg_CloseResolutionKept_DpiFromStyle`: a pixel drawing within ten percent is kept and the
  dots per inch of the style are used.
- `ImageLibrary_TryGetPicture_Raster_NotRedrawn`: a raster picture is the same for every placed width.
- `ImageLibrary_TryGetPicture_Diagram_DrawnWithoutScope`: Mermaid, PlantUML, and Vega-Lite sources are drawn as vector
  drawings without a file or scope.
- `ImageLibrary_TryGetPicture_InvalidMermaid_DiagramRenderFailed`: an erroneous diagram is a diagram failure with the
  message of the renderer.
- `ImageLibrary_TryGetPicture_SvgFile_DrawingWithTheNaturalSizeOfThePixels`: an SVG file is a drawing with the natural
  size of its pixel drawing, the same for the natural size and for the placed size, with real text.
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
- `ImageLibrary_TryGetPicture_Diagram_NoScope_IsADrawing`: with no scope a diagram is a drawing (paths and text, no
  image, no fallback reason): the scratch folder of the export is open whatever the scope.
- `ImageLibrary_TryGetPicture_Diagram_ContainedScope_IsADrawing`: a contained scope (within and block, two cases of one
  scenario) is neither asked nor widened for the scratch folder, so the diagram is a drawing with no reason.
- `ImageLibrary_TryGetPicture_Diagram_ExportUnavailable_PixelsWithItsReason`: a scratch folder that cannot be used (an
  export that says so) is a fallback with the reason of the export, never an error.
- `ImageLibrary_TryGetPicture_Diagram_ExportSourceError_ProblemWithoutPixelAttempt`: a mistake in the diagram that the
  export reports is a problem and the pixel route is not tried.
- `ImageLibrary_TryGetPicture_Diagram_ExportedSvgNotDrawable_PixelsWithTheReason`: an export whose SVG cannot be drawn
  as vectors (a gradient, a character outside the fonts) is pixels with the reason.
- `ImageLibrary_TryGetPicture_Diagram_TooManyOperations_PixelsWithTheReason`: a drawing with more operations than the
  limit is pixels with the reason.
- `ImageLibrary_TryGetPicture_Diagram_SameTextTwice_ExportedOnce`: the same diagram text is exported once however often
  it is asked for.
- `ImageLibrary_TryGetPicture_MathMl_AlwaysPixelsNoExportNoReason`: a MathML equation is always pixels, without an
  export and without a reason.
- `ImageLibrary_TryGetPicture_Diagram_Mistake_SameProblemAsThePixelRouteNoScratchPath`: a mistake in a diagram through
  the export is the same problem (code and message) as through the pixel route, with no scratch folder in the message.
- `CanvasNetSvgExport_Export_TrustedScope_SvgWithTextAndPathsAndTheNaturalSize`: the real export is
  SVG text with real text and paths, no image, the natural size of the pixels, and the notes.
- `CanvasNetSvgExport_Export_SameSourceTwice_SameText`: the export is the same text every time (the random folder name
  is not in it).
- `ImageLibrary_TryGetPicture_Diagram_EveryScope_SameDrawing`: libraries with no scope, a within scope, a block scope,
  and a trusted scope draw the same diagram as the same drawing (size, text, and no reason).
- `CanvasNetSvgExport_Export_MistakeInTheDiagram_ProblemWithLocationNoScratchFolder`: a diagram with a mistake is a
  source problem with a location and no scratch folder in the message.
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
- `ImageLibrary_ForCompilation_StartsWithTheLayerImagesAndKeepsFiguresApart` (in
  `Layout/ImageLibraryCompilationCopyTests.cs`): the library that a compilation of a loaded project gets from the
  library of the project has the layer images (and the reason that one is missing) that were read at load without
  reading the files again; a figure is read once by each library that is asked for it, so what one compilation reads is
  neither in the library of the project nor in another compilation's (a counting reader of files proves the reads).
- `ImageLibrary_ForCompilation_ManyThreadsEachWithItsOwnLibrary_GetTheSamePictures`: thirty-two threads that each take
  their own library from one library of a project draw a picture, a vector SVG, a gradient SVG as pixels, and a diagram
  as a vector drawing through a trusted scope, and every thread gets the same four pictures with no exception.
- `ImageLibrary_PictureOptions_DenyEveryFileAndGiveNoFolder`: the options of every render of CanvasNet (at the natural
  size and at a width) hold the policy of the library that denies every file and no folder to look in.
- `ImageLibrary_PictureFileAccess_DeniesAFileThatCanvasNetIsAskedToLoad`: a real PNG named by an SVG, a real data file
  of a chart, and a real included file of a diagram are loaded by CanvasNet under its default policy when it is given
  their folder (so the check can see the files), and are left out or refused (`image-access-denied`,
  `file-access-denied`) under the policy of the library.
- `ImageLibrary_TryGetPicture_SvgNamingAFileOutsideTheRoots_NeverDrawsTheFile` (in
  `Layout/ImageLibraryFileAccessTests.cs`): an SVG file of the scope that names a real, readable file outside the roots
  (by absolute path, `xlink:href`, `file:` reference, `..`, a nested SVG, or `use`) is a picture (pixels, because it
  uses an element that is not drawn as vectors) with a scope that confines file access and with a trusted scope, and the
  PDF file made from it has no pixel of the unique color of the file. The `OutsideSentinel` helper makes the real files
  in a folder of their own, next to the folder of the scope, and counts pixels of a color in every stream of a PDF file.
- `ImageLibrary_TryGetPicture_PicturesInsideTheRoots_AreDrawnAndTheirLinksAreNot`: the positive control: a picture file
  inside the roots and an SVG that draws the color itself are drawn (the count is above zero, so the check sees a drawn
  file), and a file that an SVG names is not loaded even when it is inside the roots.
- `ImageLibrary_TryGetPicture_DiagramNamingAFileOutsideTheRoots_IsRefusedAndNeverRead`: a Vega-Lite chart whose data
  file (with no scope or a scope that confines file access), and a PlantUML diagram whose included file (with every
  scope, a trusted one included, which exports the diagram in a private folder to which CanvasNet is confined), is a
  real, readable file outside the roots is a problem (`PM0026` code) and no picture, for the text of a diagram and for a
  file of the scope, and the unique text of the file is not in the message.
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
- `ImageLibrary_TryGetPicture_ChartDataOnThePixelRoute_ApprovedFileIsLoaded`: with an export that is unavailable, the
  chart is drawn into pixels from the data file that the scope approved (trusted, within, and block), which it cannot be
  without the file.
- `ImageLibrary_TryGetPicture_ChartDataThroughALinkOutOfTheRoots_RefusedWhenConfinedAndLoadedWhenFollowing`: a junction
  (a symbolic link off Windows) to a folder outside the root, a symbolic link to a file outside it, and a hard link to a
  file outside it (each skipped on a machine that cannot make it, and a failure when the run requires it,
  `FILESCOPE_REQUIRE_LINKS=1`) give a data file that within and block refuse with a message that names the confinement
  and has none of the file, and that a trusted scope loads: the decision is on the file that is opened, not on the
  written path. The race between the check and the open is the guarantee of `Scope.TryReadAllBytes` (it opens the file
  and decides on the open handle), which the file scope verifies; no test of this library races a link.
- `ImageLibrary_TryGetPicture_ChartDataThroughALinkInsideTheRoots_FollowedByWithinRefusedByBlock`: a junction inside the
  root to a folder inside it is followed by within and refused by block, and the file reached without the link is
  loaded by both.
- `ImageLibrary_TryGetPicture_ChartDataRefused_IsPM0026AndStrictMakesItAnError`: a refused data file is a Warning
  `PM0026` that names the confinement, and `ApplyStrictToLayout` makes it an Error.
- `ImageLibrary_TryGetPicture_PlantUmlIncludeAsFileUri_NeverReadsTheFile`: an include written as a `file:` reference is
  not taken as a path by PlantUML; whether the diagram is drawn or refused it has nothing of the file (no pixel of the
  color that the file sets and no path with it).
- `ImageLibrary_TryGetPicture_DiagramWithItsOwnContent_IsDrawn`: the same diagrams with their data inline are drawn in
  every kind of scope (always a drawing), so that the refusals above are the file access.
