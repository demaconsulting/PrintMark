# System Verification Design

This document describes the system-level verification strategy for PrintMarkLibrary.

## Verification Approach

The PrintMarkLibrary system is verified through system-level tests that exercise the library as a whole from the
perspective of a consumer, using only its public API and asserting on observable results, without knowledge of the
internal stages. No mocking or stubbing is used at the system level: the integrated system is exercised as a caller
would use it. System tests reside in `PrintMarkLibraryTests.cs` within the `DemaConsulting.PrintMark.Tests` project; the
tests of the subsystem and units sit beside them in the same project, and the runtime OTS items are verified in the
separate `OtsSoftwareTests` project (see *OTS Verification Evidence*).

The system requirements that concern the compiled PDF output (headings, formatting, lists, quotations, code, rules,
links, front matter, unsupported constructs, page size, default appearance, embedded fonts, wrapping, justification,
pagination, header and footer, metadata, tags, and reproducibility) are verified by scenarios that compile Markdown
through the public API and read the resulting PDF file back with PdfKit through the helper `PdfReadback.cs`: the page
count, the text and its lines with their positions, the structure tags, the link annotations, the media box, the fonts
of the glyphs, the rectangles of the page content, the metadata, and the findings of the accessibility checker. The
platform requirements are proven by the compile scenario that writes a file, on each operating system and target
framework.

The system requirements that concern projects, themes, navigation, and the larger content constructs (the project
file, the Pandoc import, the metadata layers, themes, page templates, header fields, page numbering, part starts,
tables, images, diagrams, numbering, code highlighting, admonitions, the table of contents, bookmarks, cross-file
links, signatories, the revision history, attachments, PDF/A, and custom fonts) are verified the same way, by scenarios
that compile a project that is written to a scratch folder (or Markdown text) and read the PDF file back. The new
scenarios are in `PrintMarkLibraryFeatureTests.cs`, and several are the system-level classes of the Layout and
Rendering areas that compile whole projects: `PageFlowTests.cs`, `ThemedProjectTests.cs`, `SignatoryTests.cs`,
`SignatoriesLayerTests.cs`, `SignatureFieldTests.cs`, `PageLayerTests.cs`, and `PdfAAttachmentTests.cs`. A test of a
subsystem or a unit is never cited from here; the tests of those levels are named in the verification documents of the
subsystem and the unit.

## Test Environment

- **Framework**: xUnit v3 running under the .NET SDK on the Microsoft Testing Platform
- **Execution**: `dotnet test` invoked by `build.ps1` and the CI pipeline, for `net10.0` and `net11.0`
- **Dependencies**: no external services, databases, or network access
- **Files**: the file tests work in a scratch folder of FileScope (`ScratchDirectory`), which is deleted afterwards; the
  link fixtures use the link kinds that the machine can create (a hard link everywhere, a junction on Windows, a
  symbolic link to a folder elsewhere), and a kind that it cannot create skips the test with the reason, or fails it
  when `FILESCOPE_REQUIRE_LINKS=1` (CI)
- **Isolation**: each test method creates its own data; there is no shared state between tests

## Acceptance Criteria

A system-level test run passes when every scenario below passes on every target framework without error or exception
beyond those explicitly asserted. Any unexpected exception, wrong exception type, or wrong value is a failure. The
platform requirements are proven by the same scenario passing on Windows, Linux, and macOS and on each target framework
(source-filtered links in the requirements).

## Test Scenarios

### Source: File Is Read As UTF-8 With Its Path As Name

**Test**: `PrintMarkLibrary_MarkdownSource_FromFile_ReadsUtf8TextAndKeepsPath`

Writes a UTF-8 file containing non-ASCII text, reads it with `MarkdownSource.FromFile` through the scope of the scratch
folder, and asserts that the text round-trips and that the source name is the path as supplied.

### Source: A Relative Path Is Resolved Against The Base Of The Scope

**Test**: `PrintMarkLibrary_MarkdownSource_FromFile_RelativePath_IsResolvedAgainstTheScopeBase`

Writes a file below the base folder of a scope and reads it by a relative path, asserting that the content is found and
that the source name stays the relative path, which shows that the scope, not the working directory, resolves the path.

### Source: The Link Policy Of The Scope Governs Which Files Are Read

**Test**: `PrintMarkLibrary_MarkdownSource_FromFile_LinkPolicyOfScope_GovernsWhichFilesAreRead`

Builds a root that holds a link to a folder inside it and a link to a folder outside it, and reads Markdown files
through three scopes: `within` follows the link that stays inside and refuses the one that leaves (an
`UnauthorizedAccessException`), `block` refuses both links and reads a file without a link, and `follow` reads through
both. The links are junctions on Windows and symbolic links elsewhere.

### Source: Missing File Is Reported

**Test**: `PrintMarkLibrary_MarkdownSource_FromFile_MissingFile_ThrowsFileNotFoundException`

Reads a file that does not exist and asserts that `FileNotFoundException` reaches the caller.

### Source: Invalid Arguments Are Rejected

**Test**: `PrintMarkLibrary_MarkdownSource_InvalidArguments_ThrowArgumentExceptions`

Constructs sources with a null name, an empty name, and a null text and asserts the documented exceptions.

### Diagnostics: Fields Are Exposed

**Test**: `PrintMarkLibrary_Diagnostics_Construction_ExposesAllFields`

Creates a located diagnostic and one that applies to the whole document and asserts that severity, code, message, source
name, and line are readable, that location is optional, and that the severities are ordered from `Info` to `Error`.

### Compile: Markdown Becomes A PDF File In Every Form

**Test**: `PrintMarkLibrary_Compile_Markdown_WritesPdfToStreamFileAndBytes`

Compiles one source to a stream, to a file in the scratch folder through its scope, and to bytes, and asserts that all
three are the same PDF file, that the stream is left open, that the page count of each result is the page count of the
file, and that the result has no diagnostics. This scenario is also the evidence of the platform requirements (with a
source filter for each operating system and target framework).

### Compile: A Failing Output Is Reported And Damages Nothing

**Test**: `PrintMarkLibrary_Compile_FailingOutput_ReportsIoErrorAndKeepsExistingOutput`

Compiles to a stream that fails every write, and to a path that is an existing folder with a file in it. Asserts that
the stream's `IOException` reaches the caller and the stream stays open, that the existing folder and its file are
untouched, and that no temporary file is left in the folder (the folder holds only the original entry). Like the
scenario above, it is evidence of the platform requirements, because the replacement of a file behaves differently on
each operating system.

### Compile: The Scope Governs The Output

**Test**: `PrintMarkLibrary_Compile_FilePath_ScopeGovernsOutput_RefusesOutsideRootAndNeverWritesThroughLinks`

Compiles through a contained scope whose root holds a hard link to a file outside it. Asserts that an output path
outside the root is refused (an `UnauthorizedAccessException`) and creates nothing, and that compiling onto the hard
link inside the root replaces the name with the PDF file while the file that it shared content with keeps its content.

### Diagnostics: Source And Line Are Reported Through The Whole Pipeline

**Test**: `PrintMarkLibrary_Diagnostics_SeveralSources_NameSourceAndLineOfEachConstruct`

Compiles two sources, the second with a table, an image, and an inline tag on known lines, and asserts the exact list of
diagnostics: code, source name (`two.md`), and one-based line of each construct, in order. No diagnostic is reported for
the clean first source.

### Compiled Output Scenarios

The following scenarios verify the system requirements that concern the compiled PDF document. Each compiles a small
Markdown text through the public API and reads the resulting PDF document back (text, structure, annotations, and fonts)
with an independent reader.

- `PrintMarkLibrary_MultipleSources_TwoSources_ContentAppearsInSuppliedOrder` (`PrintMark-Lib-MultipleSources`): Two
  sources compile to one document whose text follows the supplied order.
- `PrintMarkLibrary_Headings_AllSixLevels_AppearInDocumentOrder` (`PrintMark-Lib-Headings`): Six headings appear as
  headings, in order.
- `PrintMarkLibrary_InlineFormatting_EmphasisStrongStrikeCode_TextPreserved` (`PrintMark-Lib-InlineFormatting`):
  Formatted text keeps every word.
- `PrintMarkLibrary_Lists_NestedBulletAndNumbered_MarkersAndTextPresent` (`PrintMark-Lib-Lists`): Nested lists show a
  marker and the text of every item.
- `PrintMarkLibrary_BlockQuotes_QuotedText_PresentInOutput` (`PrintMark-Lib-BlockQuotes`): Quoted text is present and
  set apart.
- `PrintMarkLibrary_CodeBlocks_FencedCode_PreservedVerbatim` (`PrintMark-Lib-CodeBlocks`): The lines of a fenced block,
  with their indentation, a blank line, and Markdown-like characters, are printed as written in the fixed-pitch face,
  with the blank line kept as vertical space (two row pitches between its neighbors) and the code tagged and shaded.
- `PrintMarkLibrary_CodeBlocks_IndentedCode_PreservedVerbatimInFixedPitch` (`PrintMark-Lib-CodeBlocks`): An indented
  block keeps its runs of spaces inside a line (no reflow), a deeper indentation beyond the code marker, and the blank
  line between its parts, in the fixed-pitch face.
- `PrintMarkLibrary_CodeBlocks_LongLinesAndBlankLines_WrapAtContentEdgeAndKeepEveryLine`
  (`PrintMark-Lib-CodeBlocks`, `PrintMark-Lib-LongContent`): A code line much wider than the page is wrapped at the
  content edge (every row inside the margins, the rows together holding exactly the characters of the line), with the
  same row pitch for every row, one blank row before the line and two blank rows after it.
- `PrintMarkLibrary_CodeBlocks_LongBlockOverSeveralPages_ContinuesWithoutLossAndKeepsBlankLines`
  (`PrintMark-Lib-CodeBlocks`): A block of 150 numbered lines with a blank line after every tenth continues over several
  pages; the rows of all pages in order are exactly the numbered lines (none lost, repeated, or reordered), and on every
  page a blank line is one extra row pitch and no other gap occurs.
- `PrintMarkLibrary_ThematicBreaks_Rule_SeparatesParagraphs` (`PrintMark-Lib-ThematicBreaks`): A rule separates two
  paragraphs.
- `PrintMarkLibrary_Hyperlinks_AbsoluteLink_ProducesLinkAnnotation` (`PrintMark-Lib-Hyperlinks`): An inline https link,
  a bare address, and a mail link become link annotations, each tied to a link element of the structure; a relative
  link stays text with a warning.
- `PrintMarkLibrary_Hyperlinks_HttpAutolinksAndBareAddresses_AreClickableAndUnsafeSchemesAreText`
  (`PrintMark-Lib-Hyperlinks`): An http link, an angle-bracket web autolink, a mail autolink, and a bare `www` address
  become annotations with normalized targets and the address as the text; script and file links are text with warnings.
- `PrintMarkLibrary_FrontMatter_Block_NotPrinted` (`PrintMark-Lib-FrontMatter`): Front matter text is absent from the
  output.
- `PrintMarkLibrary_UnsupportedConstructs_TableImageHtml_WarnAndStillProducePdf`
  (`PrintMark-Lib-UnsupportedConstructs`): A table, an image, an HTML block, inline HTML tags (`PM0004` twice), and a
  footnote yield warnings and a complete document: the cell text, the alternative text, the HTML text, the inline text,
  the footnote reference as `[1]`, and the definition led by `[1]` are all in the output, and an inline HTML comment is
  absent without a warning.
- `PrintMarkLibrary_PageSize_A4AndLetter_ProduceMatchingMediaBoxes` (`PrintMark-Lib-PageSize`): Page dimensions match
  the chosen paper size.
- `PrintMarkLibrary_DefaultAppearance_NoConfiguration_ProducesStyledDocument` (`PrintMark-Lib-DefaultAppearance`): A
  document compiled without configuration is styled.
- `PrintMarkLibrary_EmbeddedFonts_CompiledDocument_EmbedsLiberationSubsets` (`PrintMark-Lib-EmbeddedFonts`): The output
  embeds the bundled fonts as subsets.
- `PrintMarkLibrary_TextWrapping_LongParagraph_WrapsInsideMargins` (`PrintMark-Lib-TextWrapping`): A long paragraph
  wraps so that every line lies between the margins and no word is lost, and a two-space hard break starts a new line.
- `PrintMarkLibrary_TextWrapping_HyphenatedWords_BreakAfterHyphenWithoutLosingCharacters`
  (`PrintMark-Lib-TextWrapping`): Long hyphenated compounds break after a hyphen (at least one line ends with a hyphen),
  every line lies inside the margins, and joining the lines (no space after a line-final hyphen, one space elsewhere)
  gives the paragraph back; a backslash break starts a new line.
- `PrintMarkLibrary_HeadingNumbers_NumberedHeadings_PrefixSectionNumbers` (`PrintMark-Lib-HeadingNumbers`): With heading
  numbers on, headings read "1", "1.1", "1.2", "2" and so on in the output text.
- `PrintMarkLibrary_Justification_JustifiedText_FillsLines` (`PrintMark-Lib-Justification`): With justification on, the
  full lines of a paragraph span the text width in the output and the last line does not.
- `PrintMarkLibrary_LongContent_LongWordAndCodeLine_StayInsideMargins` (`PrintMark-Lib-LongContent`): A very long word
  and a very long code line are wrapped inside the margins and keep all characters; the wrapping of code with its blank
  lines is also proven by the code block scenarios above.
- `PrintMarkLibrary_Pagination_LongDocument_KeepsHeadingsWithTextAndAvoidsWidowsAndOrphans`
  (`PrintMark-Lib-Pagination`): A long document continues on several pages in order; no page ends with a heading and
  paragraphs are not split to leave one line behind.
- `PrintMarkLibrary_HeaderFooter_EveryPage_ShowsTitleAndPageNumbers` (`PrintMark-Lib-HeaderFooter`): Every page shows
  the title and "Page N of M".
- `PrintMarkLibrary_UnencodableCharacters_Text_ReplacedByQuestionMarkAndReported`
  (`PrintMark-Lib-UnencodableCharacters`): A character that the fonts cannot show is replaced by a question mark and
  reported once.
- `PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker` (`PrintMark-Lib-TaggedPdf`): The structure of
  a rich document that starts below level one and skips levels is tagged with repaired heading levels, the title and
  language are recorded, page decoration is not in the structure, and the accessibility checker reports no findings.
- `PrintMarkLibrary_Deterministic_SameInputTwice_GivesIdenticalBytes` (`PrintMark-Lib-Deterministic`): Two compilations
  of the same input by separate compilers on the same runtime give identical bytes, with and without a date, with and
  without stream compression; no date is in the file unless one is given; a given date changes the bytes; and the
  uncompressed form decodes to the same text and page count as the compressed form. Two runtimes are not compared in
  one test run: the suite runs on every target framework and each run proves identical bytes on its own runtime
  (compressed bytes can differ between .NET 10 and .NET 11 and are not compared across runtimes).
- `PrintMarkLibrary_Metadata_Options_AreWrittenToInfoAndXmp` (`PrintMark-Lib-Metadata`): Title, author, subject,
  keywords, language, and date are in the information dictionary and the XMP metadata (with XML characters escaped);
  without a title option the title is the first level-1 heading, then the name of the source.
- `PrintMarkLibrary_EmptyInput_BlankSource_GivesOneBlankPageAndNote` (`PrintMark-Lib-EmptyInput`): An empty source gives
  one valid blank page and a note.
- `PrintMarkLibrary_InvalidArguments_NullEmptyDuplicateAndBadOptions_ThrowArgumentExceptions`
  (`PrintMark-Lib-InvalidArguments`): No sources, a null source, repeated names, a missing output (a null stream, a
  stream that cannot be written, and a null or empty path), and invalid options are rejected with argument exceptions
  and nothing is written.

### Project, Theme, Navigation, and Content Scenarios

The following scenarios, in `PrintMarkLibraryFeatureTests.cs`, verify the system requirements that arrived with
projects, themes, and navigation. Each writes a project or Markdown text, compiles it through the public API, and
reads the PDF file back.

- `PrintMarkLibrary_ProjectFile_PartsMetadataAndOutput_CompileInOrder` (`PrintMark-Lib-ProjectFile`): A project with a
  contents part, a body of a file and a pattern, and a revision history compiles to the file that the output template
  names; the parts follow each other in the listed order and the title is in the file. A project with an unknown key
  gives a diagnostic with the file and the line of the key.
- `PrintMarkLibrary_PandocImport_DefinitionAndTitle_CompileWithMetadata` (`PrintMark-Lib-PandocImport`): A Pandoc
  defaults file and its title file compile with the title, author, and language of the title file and numbered
  sections, and the key that has no meaning (`template`) is reported.
- `PrintMarkLibrary_MetadataLayers_FrontMatterProjectAndOptions_WinInThatOrder` (`PrintMark-Lib-MetadataLayers`): The
  same title and author in the front matter, the project, and the options resolve to the value of the highest level,
  the resolved title is in the header and in the file properties, and the front matter is not printed.
- `PrintMarkLibrary_Tables_PipeTable_IsTaggedWithHeaderAndDataCells` (`PrintMark-Lib-Tables`): A pipe table of 150 rows
  continues over pages; the structure has one table with two header cells and every data cell once, the header is
  repeated on the next page as decoration, and the accessibility checker reports nothing.
- `PrintMarkLibrary_Images_PngFigure_IsTaggedWithAlternativeTextAndCaption` (`PrintMark-Lib-Images`): A picture next to
  the Markdown file is a numbered figure with its caption; a picture that is missing is reported with its file and line
  and replaced by text.
- `PrintMarkLibrary_Diagrams_MermaidFence_IsDrawnAsFigureWithCaption` (`PrintMark-Lib-Diagrams`): A Mermaid fence is a
  figure with its caption and its source is not printed.
- `PrintMarkLibrary_FigureTableNumbering_Captions_AreNumberedAndListed` (`PrintMark-Lib-FigureTableNumbering`): Two
  diagrams and a table are numbered per kind in order and appear in the list of figures and the list of tables.
- `PrintMarkLibrary_CodeHighlighting_FenceOptions_ReachThePdfWithoutChangingTheCode` (`PrintMark-Lib-CodeHighlighting`):
  A C# fence with line numbers, a first line, and a caption prints the caption, the numbers from the first line, the
  unchanged code, and at least four different colors.
- `PrintMarkLibrary_Admonitions_NoteAndWarning_AreBoxedWithTitles` (`PrintMark-Lib-Admonitions`): A note and a warning
  show their titles and texts on filled boxes, and the file stays accessible.
- `PrintMarkLibrary_TableOfContents_TocPart_ListsHeadingsWithPageNumbersAsLinks` (`PrintMark-Lib-TableOfContents`): A
  contents part lists three headings with a link each, and the number printed for the last one is the page of its
  heading.
- `PrintMarkLibrary_Bookmarks_Headings_AreOutlineWithNamedDestinations` (`PrintMark-Lib-Bookmarks`): The outline lists
  both headings at their levels and pages, and a link of the document goes to the destination of the second heading.
- `PrintMarkLibrary_CrossFileLinks_FileAnchor_IsInternalLinkAndStrictModeReportsMissingTargets`
  (`PrintMark-Lib-CrossFileLinks`): A link to a heading of another file is an internal link, a link to a file outside
  the document is an external link on the base address, and a link to a missing heading is a warning that strict mode
  makes an error.

The remaining system requirements of this group cite scenarios of the existing system-level classes that compile whole
projects, which are named in the requirements:

- `ThemedProject_SampleTheme_DrawsFurnitureRulesAndMirroredFrame` and
  `ThemedProject_BadTemplates_ReportPm0023AndWidthMismatch` (`PrintMark-Lib-Themes`),
  `ThemedProject_Parts_UseTheirTemplatesAndCountTogether` and `PageFlow_LandscapePart_HasItsOwnMediaBox`
  (`PrintMark-Lib-PageTemplates`), and `ThemedProject_SectionField_FollowsLevelOneHeadings`
  (`PrintMark-Lib-HeaderFields`).
- `PageFlow_PageRuns_WriteLabelsAndCountPerRun` and `PageFlow_NoPageRuns_NoLabels_CoverCountsAsPageOne`
  (`PrintMark-Lib-PageNumbering`), and `PageFlow_StartRecto_InsertsCountedBlankVerso` and
  `PageFlow_EachFile_MakesOnePartPerFileWithBlankVersos` (`PrintMark-Lib-PartTemplates`).
- `PrintMarkLibrary_Signatories_*` and `PrintMarkLibrary_SignatureFields_Enabled_AreOnTheSignatureLinesAndTagged`
  (`PrintMark-Lib-Signatories`), and `PrintMarkLibrary_Revisions_*` (`PrintMark-Lib-RevisionHistory`).
- `PdfRenderer_Render_AttachmentsSources_AreEmbeddedAsAssociatedFiles` and
  `PdfRenderer_Render_AttachmentsProject_EmbedsSourcesProjectFilesAndExtraFiles` (`PrintMark-Lib-Attachments`), and
  `PdfRenderer_Render_PdfALevel_IdentifiesTheFileAndPassesTheCheckers` and
  `PdfRenderer_Render_PdfADefault_LeavesTheOutputAsItWas` (`PrintMark-Lib-PdfA`).
- `ThemedProject_CustomFont_IsLoadedAndUsed_AndBadFontIsPm0018` and
  `ThemedProject_CustomCffFont_IsSubsetWithoutDiagnostic` (`PrintMark-Lib-CustomFonts`).
