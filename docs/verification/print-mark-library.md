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

## Test Environment

- **Framework**: xUnit v3 running under the .NET SDK on the Microsoft Testing Platform
- **Execution**: `dotnet test` invoked by `build.ps1` and the CI pipeline, for `net10.0` and `net11.0`
- **Dependencies**: no external services, databases, or network access
- **Files**: the file tests create files with unique names in the temporary folder of the operating system and delete
  them afterwards
- **Isolation**: each test method creates its own data; there is no shared state between tests

## Acceptance Criteria

A system-level test run passes when every scenario below passes on every target framework without error or exception
beyond those explicitly asserted. Any unexpected exception, wrong exception type, or wrong value is a failure. The
platform requirements are proven by the same scenario passing on Windows, Linux, and macOS and on each target framework
(source-filtered links in the requirements).

## Test Scenarios

### Source: File Is Read As UTF-8 With Its Path As Name

**Test**: `PrintMarkLibrary_MarkdownSource_FromFile_ReadsUtf8TextAndKeepsPath`

Writes a UTF-8 file containing non-ASCII text, reads it with `MarkdownSource.FromFile`, and asserts that the text
round-trips and that the source name is the path as supplied.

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

Compiles one source to a stream, to a file in the temporary folder, and to bytes, and asserts that all three are the
same PDF file, that the page count of each result is the page count of the file, and that the result has no diagnostics.
This scenario is also the evidence of the platform requirements (with a source filter for each operating system and
target framework).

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
- `PrintMarkLibrary_CodeBlocks_FencedCode_PreservedVerbatim` (`PrintMark-Lib-CodeBlocks`): Code lines and indentation
  are reproduced exactly.
- `PrintMarkLibrary_ThematicBreaks_Rule_SeparatesParagraphs` (`PrintMark-Lib-ThematicBreaks`): A rule separates two
  paragraphs.
- `PrintMarkLibrary_Hyperlinks_AbsoluteLink_ProducesLinkAnnotation` (`PrintMark-Lib-Hyperlinks`): An absolute link
  becomes a link annotation; a relative link stays text.
- `PrintMarkLibrary_FrontMatter_Block_NotPrinted` (`PrintMark-Lib-FrontMatter`): Front matter text is absent from the
  output.
- `PrintMarkLibrary_UnsupportedConstructs_TableImageHtml_WarnAndStillProducePdf`
  (`PrintMark-Lib-UnsupportedConstructs`): Unsupported constructs yield warnings and a complete document.
- `PrintMarkLibrary_PageSize_A4AndLetter_ProduceMatchingMediaBoxes` (`PrintMark-Lib-PageSize`): Page dimensions match
  the chosen paper size.
- `PrintMarkLibrary_DefaultAppearance_NoConfiguration_ProducesStyledDocument` (`PrintMark-Lib-DefaultAppearance`): A
  document compiled without configuration is styled.
- `PrintMarkLibrary_EmbeddedFonts_CompiledDocument_EmbedsLiberationSubsets` (`PrintMark-Lib-EmbeddedFonts`): The output
  embeds the bundled fonts as subsets.
- `PrintMarkLibrary_TextWrapping_LongParagraph_WrapsInsideMargins` (`PrintMark-Lib-TextWrapping`): A long paragraph
  wraps so that every line lies between the margins and no word is lost.
- `PrintMarkLibrary_HeadingNumbers_NumberedHeadings_PrefixSectionNumbers` (`PrintMark-Lib-HeadingNumbers`): With heading
  numbers on, headings read "1", "1.1", "1.2", "2" and so on in the output text.
- `PrintMarkLibrary_Justification_JustifiedText_FillsLines` (`PrintMark-Lib-Justification`): With justification on, the
  full lines of a paragraph span the text width in the output and the last line does not.
- `PrintMarkLibrary_LongContent_LongWordAndCodeLine_StayInsideMargins` (`PrintMark-Lib-LongContent`): A very long word
  and a very long code line are wrapped inside the margins and keep all characters.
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
  of the same input give identical bytes, with no date in the file unless one is given.
- `PrintMarkLibrary_Metadata_Options_AreWrittenToInfoAndXmp` (`PrintMark-Lib-Metadata`): Title, author, subject,
  keywords, language, and date are in the information dictionary and the XMP metadata (with XML characters escaped);
  without a title option the title is the first level-1 heading, then the name of the source.
- `PrintMarkLibrary_EmptyInput_BlankSource_GivesOneBlankPageAndNote` (`PrintMark-Lib-EmptyInput`): An empty source gives
  one valid blank page and a note.
- `PrintMarkLibrary_InvalidArguments_NullEmptyDuplicateAndBadOptions_ThrowArgumentExceptions`
  (`PrintMark-Lib-InvalidArguments`): No sources, a null source, repeated names, a missing output, and invalid options
  are rejected with argument exceptions and nothing is written.
