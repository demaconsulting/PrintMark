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

The system requirements that concern projects, themes, navigation, and the larger content constructs (the project file,
the Pandoc import, the metadata layers, themes, page templates, header fields, page numbering, part starts, tables,
images, diagrams, numbering, code highlighting, admonitions, the table of contents, bookmarks, cross-file links,
signatories, the revision history, attachments, PDF/A, and custom fonts) are verified the same way, by scenarios that
compile a project that is written to a scratch folder (or Markdown text) and read the PDF file back. The scenarios are
in `PrintMarkLibraryFeatureTests.cs` and `PrintMarkLibraryPictureOptionsTests.cs`; the scenarios of TeX math (inline,
display, and numbered equations, their numbers and references, their structure, and the switch that turns them off) are
in `PrintMarkLibraryMathTests.cs`, those of math in every place that lays text out (headings, tables, captions, links,
the contents, and the plain places) are in `PrintMarkCompilerMathContextTests.cs`, and those of the tool in
`MathIntegrationTests.cs`; the scenarios of signatories, signature fields, and the revision history are in the classes
`SignatoryTests.cs` and `SignatureFieldTests.cs` of the Layout folder, whose tests carry the system prefix
`PrintMarkLibrary_` and use only the public API. The scenarios of the text fidelity features (letter spacing, the gap
between a number and its title, inline code and list typography, the content gap of the rules, character styles, the
stacked layout of the signatories, their restated defaults, and the maintenance procedure sample) are in
`PrintMarkLibraryTextFidelityTests.cs`, with those of `PrintMarkLibraryFeatureTests.cs` that belong to the same
requirements. The scenarios of the fidelity polish features (the drawn connector and the leader spacing of the table of
contents, the number gap below the old floor, the row gap of the stacked signatories, small capitals, the space kept at
the top of a page, their restated defaults, and their wrong values) are in `PrintMarkLibraryFidelityPolishTests.cs`. The
scenarios of the themed-project features (the furniture, rules, and mirrored frame of a sample theme, the section field,
page templates of parts, heading numbers, kerning, and custom fonts) are in `PrintMarkLibraryLayoutTests.cs`. The
scenarios of the help cards of the library (what the catalog teaches, how a host composes it, and that the examples
compile through the public compiler) are in `PrintMarkLibraryHelpTests.cs`. The scenarios of the Pandoc constructs
(fancy lists, heading attributes, page breaks, line blocks, and span attributes) are in
`PrintMarkLibraryPandocParityTests.cs`. The scenarios of the bundled Montserrat family (no `fonts` entry, restricted
file access, strict mode, PDF/A-3 output, and identical bytes) are in `PrintMarkLibraryMontserratTests.cs`. The
scenarios of the font weights (the `weight` key, the derived text, the weight slots of a custom family, the SVG
`font-weight`, and the new faces in PDF/A-3 output) are in `PrintMarkLibraryFontWeightTests.cs`. A system requirement
cites only tests with the prefix `PrintMarkLibrary_`; the tests of a subsystem or a unit (for example the page-flow and
the PDF/A-and-attachment scenarios of the Layout and Rendering areas) are never cited from here, and they are named in
the verification documents of the subsystem and the unit.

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

### Source: A Document On Another Volume Renders Its Include And Pictures

**Test**: `PrintMarkLibrary_CrossVolume_DocumentOnAnotherVolume_RendersIncludeAndImages`,
`PrintMarkLibrary_CrossVolume_ProjectOnAnotherVolume_RendersIncludeAndImages`, and
`PrintMarkLibrary_CrossVolume_FromResource_AnchoredLocationNamesTheSourceAndRendersIncludeAndImages`

Puts a document, its include, two pictures, and the data of a chart on a `subst` drive (Windows; the tests skip where
that is not available) and reads the document by its full path through a scope whose base folder is on another volume
and that allows the folder of the document, as a file, as a project, and as a resource. Asserts that the include text,
the figures with their captions, and the chart are in the PDF and that the compilation has no diagnostic. See
*Other volume* in the Compiler verification.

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

### Diagnostics: A Code Is Found By Its Constant And Described By The Catalog

**Test**: `PrintMarkLibrary_DiagnosticCatalog_ReportedDiagnostic_IsFoundByItsConstantAndDescribed`

Compiles a document with a relative link to a file that is not part of the document, picks the one diagnostic by
`DiagnosticCodes.UnsupportedLinkTarget`, and asserts that `DiagnosticCatalog.Find` returns an entry with the severity of
the diagnostic, the name of the constant, and the strict-mode flag, and that the entry is in `DiagnosticCatalog.All`.

### Diagnostics: A Host Sets The Level Of Single Codes

**Test**: `PrintMarkLibrary_SeverityOverrides_StrictProjectAndPlainSources_OverrideBeatsStrictForTheNamedCode`

Loads a strict project with a link to a file that is not part of the document (`PM0006`) three ways and compiles it:
with no override (the diagnostic is an error and `Success` is false), with `ProjectOverrides.SeverityOverrides` that set
the code to a warning (the diagnostic is a warning and `Success` is true), and the same Markdown as plain sources with
`CompileOptions.SeverityOverrides` that set the code to an error (`Success` is false). A compiler that is created with
the override of a code that the catalog does not define (`PM9999`) throws an `ArgumentException`. The rule that the
`severity` key of a project file can only raise a severity is verified by the unit tests of the ProjectLoader and
Compiler units (`ProjectLoaderSeverityFloorTests` and `PrintMarkCompilerSeverityTests`) and, with the tool as a process,
by `CompileCommand_Run_Project_StrictFlag_ProjectFileLoweringTheLinkCode_StillFailsAndWritesNoPdf`.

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

**Test**: `PrintMarkLibrary_Compile_FilePath_ContainedScope_DecidesLinksAtTheDestinationByTheMode`

Compiles through contained scopes onto a hard-linked name (both `Within` and `Block` refuse it with `HardLinkRefused`
and change neither name) and onto a symbolic link to a file in the root (`Block` refuses it with `LinkRefused`; `Within`
writes through to the file it names and keeps the link; the symbolic-link part is skipped where links cannot be
created).

### Host Inputs: Host Project And Theme Outside The Content Roots

**Test**: `PrintMarkLibrary_HostInputs_HostProjectAndThemeOutsideContentRoots_CompileWhileContentStaysConfined`

Through the public API only: the content (a Markdown file with a picture outside the roots) lies in `docs`, the project
file in `build`, and the theme with its font and logo in `themes`, with a trusted host scope and a content scope
confined to `docs`. Asserts that the project loads with no diagnostic, the text is set in the font of the theme, the
logo of the theme is the only image of the file, and the picture outside the content roots is refused with one PM0024
diagnostic while the compilation succeeds.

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
- `PrintMarkLibrary_FancyLists_PrintTheirMarkersInTheListStructure` (`PrintMark-Lib-FancyLists`): A document with a list
  of letters in parentheses, one of roman numerals that starts at four, and one of automatic numbers prints the markers
  `(a) (b) (c)`, `iv. v.`, and `1. 2.` in the label elements of three lists with seven items, keeps the words of the
  items, and has no accessibility finding.
- `PrintMarkLibrary_FancyLists_SentenceThatStartsWithAMarker_IsAParagraph` (`PrintMark-Lib-FancyLists`): A document
  whose paragraphs start with `(a) is a sentence.`, `J.  Smith wrote it.`, and `i. is a sentence too.` has no list
  element, no label, and no diagnostic, and prints the sentences as written, while `(a)` and `(b)` on two lines print
  the labels `(a)` and `(b)`.
- `PrintMarkLibrary_HeadingAttributes_AreNotPrintedAndControlNumberAndContents` (`PrintMark-Lib-HeadingAttributes`):
  With numbered headings and a contents part, `{-}`, `{.unnumbered}`, and `{.unlisted}` are printed nowhere; the heading
  with `{-}` has no number and the numbers of the other headings are not moved; the unlisted heading is not in the
  contents and is in the outline; there is no accessibility finding.
- `PrintMarkLibrary_PageBreaks_StartNewPages` (`PrintMark-Lib-PageBreaks`): `\newpage` and `<pagebreak/>` make three
  pages out of a document that is one page without them, the markers are not printed, and each page starts with the
  text that follows its break.
- `PrintMarkLibrary_LineBlocks_KeepTheirLines` (`PrintMark-Lib-LineBlocks`): Three lines that start with bars are three
  lines under each other without a bar, and the second line, written with an indent, starts to the right of the others.
- `PrintMarkLibrary_SpanAttributes_PrintTheTextAndReportInformation` (`PrintMark-Lib-SpanAttributes`): In a strict
  project, a span with a style attribute prints its words alone, the compilation succeeds, and the one diagnostic
  `PM0051` is information.
- `PrintMarkLibrary_PandocConstructs_AreAccessibleAndDeterministic` (`PrintMark-Lib-FancyLists`): A document with every
  construct has no accessibility finding and compiles to the same bytes twice.
- `PrintMarkLibrary_PandocTables_RenderAsRealTables` (`PrintMark-Lib-PandocTables`): A document with a simple table with
  a caption, a multiline table, and a headerless table has three `Table` elements, eight rows, five header cells (`TH`,
  the header of the first two tables) and fourteen `TD` cells, one heading only, the caption in a `Caption` element, the
  text of a multiline cell on one line, no line of dashes in the text, and no diagnostic.
- `PrintMarkLibrary_PandocTables_AlignmentAndWidthsAreVisible` (`PrintMark-Lib-PandocTables`): The numbers of a column
  whose header is flush right end at the same place, and the second column of a multiline table starts far to the right
  of the first because the dashes give it its width.
- `PrintMarkLibrary_PandocTables_AreAccessibleAndDeterministic` (`PrintMark-Lib-PandocTables`): The document with every
  table form has no accessibility finding and compiles to the same bytes twice.
- `PrintMarkLibrary_PandocTables_MultilineContinuationLine_IsOneCellOfOneRow` (`PrintMark-Lib-PandocTables`): The
  multiline table of the issue, whose last cell wraps over two source lines, is a PDF/A-3u table of a header row and two
  body rows (three rows, three header cells, six body cells), the text of both lines is in the one cell, nothing is
  reported, the structure is accessible, and the same bytes come out twice.
- `PrintMarkLibrary_PandocTablesNotRecognized_AreReportedAndFailStrict` (`PrintMark-Lib-PandocTablesReported`): A header
  with a line of dash groups and no row gives the diagnostic `PM0050` as a warning and a successful compilation, and as
  an error and a failed compilation in a strict project; in both the text is printed and is no table and no heading.
- `PrintMarkLibrary_BlockQuotes_QuotedText_PresentInOutput` (`PrintMark-Lib-BlockQuotes`): Quoted text is present and
  set apart.
- `PrintMarkLibrary_CodeBlocks_FencedCode_PreservedVerbatim` (`PrintMark-Lib-CodeBlocks`,
  `PrintMark-Lib-CodeBlockBlankLines`): The lines of a fenced block, with their indentation, a blank line, and
  Markdown-like characters, are printed as written in the fixed-pitch face, with the blank line kept as vertical space
  (two row pitches between its neighbors) and the code tagged and shaded.
- `PrintMarkLibrary_CodeBlocks_IndentedCode_PreservedVerbatimInFixedPitch` (`PrintMark-Lib-CodeBlocks`): An indented
  block keeps its runs of spaces inside a line (no reflow), a deeper indentation beyond the code marker, and the blank
  line between its parts, in the fixed-pitch face.
- `PrintMarkLibrary_CodeBlocks_TabsAndTrailingBlankLines_AreExpandedAndDropped` (`PrintMark-Lib-CodeBlocks`): A tab at
  the start of a line and inside a line is expanded to the next tab stop of four columns, and the two blank lines at the
  end of the block take no vertical space.
- `PrintMarkLibrary_CodeBlocks_LongLinesAndBlankLines_WrapAtContentEdgeAndKeepEveryLine`
  (`PrintMark-Lib-CodeBlockLongLines`, `PrintMark-Lib-CodeBlockBlankLines`, `PrintMark-Lib-LongContent`): A code line
  much wider than the page is wrapped at the content edge (every row inside the margins, the rows together holding
  exactly the characters of the line), with the same row pitch for every row, one blank row before the line and two
  blank rows after it.
- `PrintMarkLibrary_CodeBlocks_LongLineWithSpaces_WrapsAtSpacesUnderAHangingIndent`
  (`PrintMark-Lib-CodeBlockLongLines`): A command of many words is wrapped at its spaces, so that every word stays whole
  and the text is complete, and every row after the first starts to the right of the first row (the hanging indent).
- `PrintMarkLibrary_CodeBlocks_WordWiderThanThePage_IsCutBetweenCharacters` (`PrintMark-Lib-CodeBlockLongLines`): A
  word of 200 characters is cut between characters at the content edge, every row ends inside the margin, and the rows
  together hold the word.
- `PrintMarkLibrary_CodeBlocks_LongBlockOverSeveralPages_ContinuesWithoutLossAndKeepsBlankLines`
  (`PrintMark-Lib-CodeBlockBlankLines`): A block of 150 numbered lines with a blank line after every tenth continues
  over several pages; the rows of all pages in order are exactly the numbered lines (none lost, repeated, or
  reordered), and on every page a blank line is one extra row pitch and no other gap occurs.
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
  (`PrintMark-Lib-UnsupportedConstructs`): A table, a remote image, an HTML block, and inline HTML tags (`PM0004` twice)
  yield warnings and a complete document: the cell text, the alternative text, the HTML text, the inline text without
  its tags (`Inline spanned text and comment.`), and a footnote that is placed as a note (the number after `Note`, the
  note text with its label, and no `PM0005`) are all in the output, and an inline HTML comment is absent without a
  warning.
- `PrintMarkLibrary_UnsupportedConstructs_KnownInlineTags_DoNotShowAndBreakInTableCell`
  (`PrintMark-Lib-UnsupportedConstructs`): A table cell `first<br>second` and a sentence with bold, code, and span tags
  compile successfully; the PDF file has no `<`, reads `It is bold, code, and plain.`, shows `first` and `second` on
  different lines, and has seven `PM0004` warnings and nothing else.
- `PrintMarkLibrary_Scripts_HtmlSupAndSub_AreDrawnLikeTheMarkdownForms` (`PrintMark-Lib-InlineFormatting`): The table
  and paragraph of #67 with `<sup>` and `<sub>` give no diagnostic, extract as `107 s-1`, `H2O`, and `mm/s2, CO2` with
  the same glyph sizes and baseline shifts as the `^..^` and `~..~` forms, are identical in a second build, and pass the
  PDF/A (`A3a`, `A3u`) and accessibility checks.
- `PrintMarkLibrary_Scripts_HtmlSupAndSubInHeadingLinkEmphasisTableAndContents_AreDrawnLikeTheMarkdownForms`
  (`PrintMark-Lib-InlineFormatting`): A strict project with a contents part and a list of tables, whose `<sup>` and
  `<sub>` stand in a heading, link text, emphasis, strong emphasis, a table cell, and a table caption, reports nothing,
  has on every page (the contents and the list of tables included) the glyphs, sizes, and rises of the Pandoc forms and
  the same structure element for element, reads `Rate 107 of H2O` in the contents, the H1, and the bookmark, raises the
  heading script and lowers the script of the link text, has the one web link to its address, is identical in a second
  build, and passes the PDF/A (`A3a`, `A3u`) and accessibility checks.
- `PrintMarkLibrary_Scripts_HtmlDelSAndStrike_DrawTheStrikethroughLine` (`PrintMark-Lib-InlineFormatting`): `<del>`,
  `<s>`, and `<strike>` each add the painted line of a strikethrough and report nothing.
- `PrintMarkLibrary_Brackets_UnmatchedBeforeLink_ArePrintedAsText` (`PrintMark-Lib-InlineFormatting`): The two
  paragraphs of #68 give no diagnostic, extract with every interval bracket (`[10, 20) next to a link.`), are identical
  in a second build, and pass the PDF/A (`A3a`, `A3u`) and accessibility checks.
- `PrintMarkLibrary_UnsupportedConstructs_UnknownInlineTag_StaysVisibleInThePdf`
  (`PrintMark-Lib-UnsupportedConstructs`): A sentence with the placeholder `<file>` compiles successfully, the PDF file
  reads `Copy the result to <file> and then close it.`, and one `PM0004` warning that names the tag is reported.
- `PrintMarkLibrary_HtmlComments_BlockAndInline_AreDroppedSilently` (`PrintMark-Lib-HtmlComments`): A comment in a block
  of its own and one inside a paragraph are absent from the output, the text around them reads on, and no diagnostic
  of any severity is reported.
- `PrintMarkLibrary_PageSize_A4AndLetter_ProduceMatchingMediaBoxes` (`PrintMark-Lib-PageSize`): Page dimensions match
  the chosen paper size.
- `PrintMarkLibrary_DefaultAppearance_NoConfiguration_ProducesStyledDocument` (`PrintMark-Lib-DefaultAppearance`): A
  document compiled without configuration is styled.
- `PrintMarkLibrary_EmbeddedFonts_CompiledDocument_EmbedsLiberationSubsets` (`PrintMark-Lib-EmbeddedFonts`): The output
  embeds the Liberation fonts of the font packages as subsets.
- `PrintMarkLibrary_MontserratWithoutFontsEntry_DrawsAllFourStyles` (`PrintMark-Lib-BundledMontserrat`, in
  `PrintMarkLibraryMontserratTests.cs`): A theme that sets `font: Montserrat` for the body and the headings and defines
  no font compiles with no diagnostic, the heading and the text in the four styles (regular, bold, italic, and bold
  italic) are drawn with the four Montserrat faces, each embedded as a subset.
- `PrintMarkLibrary_MontserratUnderRestrictedAccessAndStrict_ReportsNothing` (same requirement): The same
  project loaded through a scope that confines file access (within and block) or a trusted one, with or without strict
  mode, compiles with no diagnostic at all (no `PM0018`, no `PM0035`) and draws the text in Montserrat.
- `PrintMarkLibrary_MontserratInPdfA_EmbedsTheFacesAndPasses` (same requirement, one case for each of the PDF/A
  levels `A3a`, `A3b`, and `A3u`): The strict project compiles with no diagnostic, the accessibility checks find
  nothing, the four faces are embedded as subsets with their own names, and the file is far smaller than the fonts.
- `PrintMarkLibrary_MontserratTwice_IsByteIdentical` (same requirement): The same project compiled twice
  gives the same bytes.
- `PrintMarkLibrary_WeightsInTheTheme_ChooseTheFacesAndTheDerivedTextFollowsTheRules` (`PrintMark-Lib-FontWeights`, in
  `PrintMarkLibraryFontWeightTests.cs`): A theme with a Light Montserrat body and table, an ExtraBold heading, a `900`
  heading, and a span class of weight `medium` compiles with exactly three `PM0052` warnings (Montserrat has no Light
  Italic, no Medium, and no Black face), each naming the theme file, the style, and the key that asked (the Light
  Italic one the `weight` of `body`, for its emphasized text; the Medium one the span class `soft`; the Black one `h2`)
  and the theme file and line of the key as the source and line; the body is drawn in Light, the heading and
  the strong word in it in ExtraBold, emphasis in the italic face, the strong word of the body in Bold, bold italic in
  Bold Italic, the code in Liberation Mono Regular, the span in Regular (the nearest face), the table header in Bold,
  and the cell in Light.
- `PrintMarkLibrary_BoldAndWeightDisagree_WeightIsDrawnAndWarned` (same requirement, strict and not): A span class that
  states `bold: true` and `weight: thin` gives one `PM0012` warning that names the conflict (an error in strict mode,
  which refuses the project), and the text is drawn in the face of the weight (Light for 100).
- `PrintMarkLibrary_MontserratCover_ExtraBoldTitleAndLightSubtitleUnderRestrictedAccessAndStrict` (same requirement,
  four cases: within, block, and trusted scopes): A cover whose text layer has a title in `weight: extra-bold` and a
  subtitle in `weight: light` compiles with no diagnostic, strict or not, the title is drawn in Montserrat ExtraBold and
  the subtitle in Montserrat Light, and both faces are embedded as subsets.
- `PrintMarkLibrary_NewFacesInPdfA_AreEmbeddedAndPass` (same requirement, one case for each of the PDF/A levels `A3a`,
  `A3b`, and `A3u`): The strict project with the cover and a Noto Sans body in italic, bold, and bold italic compiles
  with no diagnostic, the accessibility checks find nothing, and Montserrat ExtraBold and Light and Noto Sans Bold,
  Italic, and Bold Italic are embedded as subsets with their own names.
- `PrintMarkLibrary_WeightTheFamilyLacks_DrawsTheNearestFace` (same requirement): Light and Black headings and a weight
  600 body in Liberation Sans compile with three `PM0052` warnings (Light, Semi-Bold, and Black) and are drawn in the
  regular, the bold, and the bold face.
- `PrintMarkLibrary_WeightsTwice_IsByteIdentical` (same requirement): The same project compiled twice as PDF/A-3u gives
  the same bytes.
- `PrintMarkLibrary_CustomFontWeightSlots_DrawTheFaceOfTheSlot` (`PrintMark-Lib-CustomFontWeights`, three cases: within
  and block scopes, and PDF/A-3u): A theme that defines the family Brand from three Montserrat files as `regular`,
  `light`, and `extra-bold` (relative to the project folder) and sets the body in `light`, the heading in `extra-bold`,
  and a second heading in `black` compiles (not strict) with two `PM0052` warnings, no Light Italic and no Black face
  of Brand; the body and an italic word are drawn with
  the light file, and both headings with the extra-bold file.
- `PrintMarkLibrary_SvgFontWeight_DrawsTheRealFacesInStrictConfinedMode` (`PrintMark-Lib-SvgFontWeight`): An SVG file
  with Montserrat text of `font-weight` 300, 800, and `bold`, shown as a figure, compiles in strict mode with a confined
  scope and no diagnostic, and the PDF file embeds Montserrat Light, ExtraBold, and Bold.
- `PrintMarkLibrary_BodyWeightTheFamilyLacks_IsOneWarningForManyRunsOfText`,
  `PrintMarkLibrary_BodyWeightTheFamilyLacks_IsAnErrorInStrictMode`,
  `PrintMarkLibrary_StandardCasesAndExactWeights_ReportNothingInStrictMode`, and
  `PrintMarkLibrary_ThemeWeightLightOnLiberationMono_IsReportedWithItsPlace` (`PrintMark-Lib-FaceNotAvailable`, in
  `PrintMarkLibraryFaceFallbackTests.cs`): a face that a theme style asks for and that a family lacks is one `PM0052`
  warning however much text asks for it, with the theme file, style, and key in the message and the file and line of the
  key in the diagnostic, an error with a failed result in a strict project (also `weight: light` on Liberation Mono),
  and nothing in the standard cases, the weights that Montserrat has, derived text, or characters that other families
  draw (see *Compiler Verification* for the scenarios).
- `PrintMarkLibrary_SvgSemiBoldSansAndMono_CompilesStrictWithoutFaceFindings`,
  `PrintMarkLibrary_SvgTextWeightTheFamilyLacks_IsSilent`,
  `PrintMarkLibrary_SvgTextItalicAndWeightWithNoMatchingFace_IsSilent`,
  `PrintMarkLibrary_DiagramsAndMath_ReportNoFaceFindingsInStrictMode`, and
  `PrintMarkLibrary_SvgTextNextToThemeRequest_DoesNotChangeTheOncePerKeyReport` (`PrintMark-Lib-PictureTextFaces`, in
  `PrintMarkLibraryFaceFallbackTests.cs`): the text of a picture is never a finding: SVG with `font-weight="600"` in
  `sans-serif` and `monospace` (the reported defect), weights 100, 300, and 900 in Liberation Sans, Light Italic in
  Montserrat, `oblique`, `lighter`, and `bolder`, and a custom family with a regular face only, a Mermaid diagram, a
  Vega-Lite chart, and TeX math all compile in a strict project with success and no `PM0052`; and an SVG that asks
  Liberation Mono for 300, 600, and Light Italic next to a Light Liberation Mono theme body gives the same single
  finding, message, and place as the document without the picture.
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
- `PrintMarkLibrary_HeaderFooter_EveryPage_ShowsTitleAndPageNumbers` (`PrintMark-Lib-HeaderFooter`): Every page of the
  default template shows the title and "Page N of M".
- `PrintMarkLibrary_HeaderFooter_CoverTemplate_HasNoFurnitureAndBodyKeepsIt` (`PrintMark-Lib-HeaderFooter`): In a
  project with a cover and a body, the cover page shows neither the title nor a page number, and the body page shows
  the title and "Page 2 of 2" (the cover counts as page 1).
- `PrintMarkLibrary_UnencodableCharacters_Text_ReplacedByQuestionMarkAndReported`
  (`PrintMark-Lib-UnencodableCharacters`): A character that no font face can show is replaced by a question mark and
  reported once per distinct character as a warning (`PM0035`).
- `PrintMarkLibrary_Fonts_UncoveredCharacter_IsPM0035WarningAndErrorWhenStrict`
  (`PrintMark-Lib-UnencodableCharacters`, `PrintMark-Compiler-StrictModeCharacters`): A private-use character (U+E000),
  which no face of the font packages covers, is replaced by a question mark and reported as one `PM0035` warning in a
  compilation without a project and in a project that is not strict, and as an error, with an unsuccessful result, in a
  strict project; the other characters of the text are unchanged.
- `PrintMarkLibrary_UnencodableCharacters_ZeroWidthBreakCharacters_AreNotReported`
  (`PrintMark-Lib-UnencodableCharacters`): A zero-width space, a word joiner, and a byte-order mark inside text are
  neither replaced nor reported; the soft hyphen is neither reported (`PrintMarkLibrary_BreakHints_*` documents with
  `&shy;` have no diagnostic) nor replaced, and the layout keeps the zero-width space and the soft hyphen for the line
  breaker in a font without their glyph (`BlockLayouter_Layout_HintCharacters_SurviveInEveryBundledFamily`).
- `PrintMarkLibrary_Fonts_MixedSymbolsParagraph_RendersWithoutPM0035AndEmbedsExpectedFaces`
  (`PrintMark-Lib-SymbolFallback`): A paragraph with Latin text and a check mark, a cross, a warning sign, an arrow, and
  an emoji compiles without a `PM0035` (and without the retired `PM0008`), the symbols are not replaced by substitute
  characters or question marks (the text extracts again with the symbols as written), and the saved file embeds subsets
  of the
  fallback faces next to the face of the text.
- `PrintMarkLibrary_SystemFonts_Default_ScriptCharacterIsPM0035WithSuggestion` (`PrintMark-Lib-SystemFonts`): With the
  default options (`UseSystemFonts` is off), a CJK character is replaced by a question mark and reported as a `PM0035`
  warning that suggests `--system-fonts`, a private-use character is reported without the suggestion, no note about an
  installed font appears, and the result is successful.
- `PrintMarkLibrary_SystemFonts_On_BundledTextUnchangedAndInstalledFontReportedOrStillMissing`
  (`PrintMark-Lib-SystemFonts`): Through the public API and the real fonts of the machine, whatever they are: a text
  that the bundled fonts cover gives exactly the same bytes with and without the option and no note; a CJK character is
  drawn with an installed font and reported once as information, or, on a machine without such a font, stays a `PM0035`
  warning without the suggestion; the result is successful either way; and a PDF/A-3u file with the option has no PDF/A
  and no accessibility finding. The behavior with known fonts (which face, in what order, which is skipped) is verified
  with the fixture fonts by the tests of the FontLibrary and Compiler units.
- `PrintMarkLibrary_FallbackFonts_AcceptanceText_IsStrictCleanAndLatinKeepsStyleFont`
  (`PrintMark-Lib-ThemeFallbackFonts`): A strict project whose theme defines the fixture CJK font (a subset of Noto Sans
  JP) next to the theme and names it in `typography.fallback-fonts` compiles a sentence of Latin words and five
  ideographs (Japanese U+65E5 U+672C U+8A9E and Chinese U+4E2D U+6587, which the bundled fonts do not have) with no
  diagnostic above information, on a machine where the installed fonts must not be asked (the face source of the
  options fails when called); the text of the PDF file has the sentence, the Latin letters are drawn with Liberation
  Sans, the five ideographs with one other font (the theme font), every embedded subset holds the glyphs that are
  drawn, and the accessibility checker finds nothing. This is the acceptance case of the issue.
- `PrintMarkLibrary_FallbackFonts_EveryPlaceThatDrawsText_UsesTheThemeFont` (`PrintMark-Lib-ThemeFallbackFonts`): A
  heading, body text, a table header and cell, a list item, a quotation, an admonition, inline code, a figure caption,
  and a header and a footer written from a constant and a field draw their ideographs with the theme font, with no
  diagnostic above information and no question mark in the text.
- `PrintMarkLibrary_FallbackFonts_SvgText_IsVectorTextWithTheThemeFont` (`PrintMark-Lib-ThemeFallbackFonts`): A
  diagram-like SVG file whose label has Latin and Japanese words is drawn as vector text (no `PM0038`, no image object
  in the file), the ideographs with the theme font and the Latin letters with Liberation Sans, and the text of the file
  has the label.
- `PrintMarkLibrary_FallbackFonts_BundledText_IsByteIdenticalWithAndWithoutTheKey` (`PrintMark-Lib-ThemeFallbackFonts`):
  A document of Latin text, a check mark, an arrow, and an accented letter gives the same bytes whether or not the theme
  names the fallback font, so the key acts only on characters that no bundled font has.
- `PrintMarkLibrary_TaggedPdf_CompiledDocument_PassesAccessibilityChecker` (`PrintMark-Lib-TaggedPdf`): The structure of
  a rich document that starts below level one and skips levels is tagged with repaired heading levels, the title and
  language are recorded, page decoration is not in the structure, and the accessibility checker of PdfKit
  (`PdfUaChecker`, the evidence named in the requirement) reports no finding and the library's own check adds no
  `PM0011` warning. The checker is a finder of common structural defects, so the scenario proves tagged structure that
  passes it, not conformance to the whole of PDF/UA.
- `PrintMarkLibrary_TableStructure_RowsCutByPageBreak_CompileWithoutFindings` and
  `PrintMarkLibrary_TableStructure_RowTallerThanPage_CompilesWithoutFindings` (`PrintMark-Lib-TaggedPdf`): generated
  documents (numbered tokens only) with tables of three rows that are each taller than half a page (the long text in the
  last column and in the middle column) and with one row taller than two pages, compiled as a project with a table theme
  (the vertical alignment top, middle, and bottom, a repeated header, stripes, padding, and a width of 99 percent) under
  `--strict`: no diagnostic of any kind (so no `PM0011`), every row of the structure has three cells in column order,
  and the long cell holds all its text across the page break.
- `PrintMarkLibrary_Deterministic_SameInputTwice_GivesIdenticalBytes` (`PrintMark-Lib-Deterministic`): Two compilations
  of the same input by separate compilers on the same runtime (and so the same library version, which is the producer
  text) give identical bytes, with and without a date, with and
  without stream compression; no date is in the file unless one is given; a given date changes the bytes; and the
  uncompressed form decodes to the same text and page count as the compressed form. Two runtimes are not compared in
  one test run: the suite runs on every target framework and each run proves identical bytes on its own runtime
  (compressed bytes can differ between .NET 10 and .NET 11 and are not compared across runtimes).
- `PrintMarkLibrary_Fonts_SameInputTwice_IsByteIdentical` (`PrintMark-Lib-Deterministic`): Two compilations of a
  document with Latin text and symbols drawn with fallback faces (a check mark, a cross, an arrow, and an emoji) by
  separate compilers on the same runtime give identical bytes, so that the choice of the fallback faces and the order of
  the embedded fonts are the same every time.
- `PrintMarkLibrary_PdfA_WithoutDate_RecordsTheFixedDateAndNeverTheClock` (`PrintMark-Lib-Deterministic`): The one
  exception to "a date only when supplied": a PDF/A file compiled without a date records the fixed date 1970-01-01 and
  reports `PM0033` as an information, two compilations are identical (so no clock value is used), and a file without
  PDF/A and without a date has no date and no `PM0033` (`PrintMark-Lib-Deterministic`, and `PrintMark-Lib-Metadata` for
  the date that the file records).
- `PrintMarkLibrary_Determinism_FixedInputs_TwoCompilesGiveIdenticalBytes` (`PrintMark-Lib-Deterministic`): the fixed
  document compiled twice by separate compilers is identical for four option sets: compressed with both dates and an
  identifier, uncompressed with a creation date, PDF/A-3b with attached sources, a date, and an identifier, and PDF/A-3u
  with attached sources and no date at all.
- `PrintMarkLibrary_Determinism_AnyCulture_GivesTheSameBytes` (`PrintMark-Lib-Deterministic`): the pinned fixture
  compiled under the cultures `tr-TR`, `de-DE`, and `ar-SA` is identical to the invariant-culture file; a host without
  the culture data has nothing to vary and the scenario returns.
- `PrintMarkLibrary_Determinism_ProjectInAnotherFolder_GivesTheSameBytes` (`PrintMark-Lib-Deterministic`): the same
  project (PDF/A-3b, attached sources) in a folder three levels deep and in a folder of another name compiles to the
  same bytes.
- `PrintMarkLibrary_Determinism_FixedFixture_MatchesPinnedDigest` (`PrintMark-Lib-Deterministic`,
  `PrintMark-Lib-DeterminismOptions`): a fixed document (headings, inline formatting, lists, a table, a highlighted code
  block, a footnote, and a quotation) compiled without compression, with a creation date, a modification date, a
  document identifier, and a fixed producer text (the version of the build is not fixed) has the SHA-256 digest that the
  test pins. The test project targets .NET 10 and .NET 11 and the continuous integration runs it on Windows, Linux, and
  macOS, so the one constant is the evidence that an uncompressed file does not depend on the runtime or the operating
  system; the message of a failure prints the new digest and says that a difference across runtimes is a defect, while a
  difference after a change of the output (a new PrintMark, PdfKit, Fonts, or Markdig version) is expected and the
  constant is replaced. The digest was checked on .NET 10 and .NET 11 on Windows when it was set.
- `PrintMarkLibrary_Metadata_Options_AreWrittenToInfoAndXmp` (`PrintMark-Lib-Metadata`): Title, author, subject,
  keywords, language, and date are in the information dictionary and the XMP metadata (with XML characters escaped);
  without a title option the title is the first level-1 heading, then the name of the source.
- `PrintMarkLibrary_Metadata_PdfTitle_FrontMatterTemplateSetsInfoAndXmpTitle` (`PrintMark-Lib-Metadata`): A `pdf-title`
  template in the front matter is the title of the information dictionary and of the XMP metadata, the outline keeps
  the heading, the file is valid PDF/A-3 and PDF/UA, and a title option wins.
- `PrintMarkLibrary_Metadata_PdfAuthorSubjectKeywords_FrontMatterTemplatesSetInfoAndXmp` (`PrintMark-Lib-Metadata`):
  `pdf-author`, `pdf-subject`, and `pdf-keywords` templates in the front matter are the author, the subject, and the
  keywords of the information dictionary and of the XMP metadata, the file is valid PDF/A-3 and PDF/UA, and the options
  win.
- `PrintMarkLibrary_Metadata_Producer_NamesTheLibraryVersionWithoutBuildMetadata` (`PrintMark-Lib-Metadata`): A file
  made with the default options has the producer `DemaConsulting.PrintMark` followed by a space and the release
  version of the library assembly without the commit after the plus sign, and the XMP producer and creator tool equal
  the information dictionary.
- `PrintMarkTool_NativeProject_MissingFieldReports_AreParsableWithTheMetadataFileAndLine`
  (`PrintMark-Lib-MissingFieldLocation`): The tool run on a project whose header reads `{docnumber}` and whose signatory
  group has the empty text `N/A: {reason}` prints two lines of the form `Info: file:line: PM0015: ...` (stdout) at the
  front matter of the document (`a.md`, line 2; neither field is set in any file, so not the `metadata` key of the
  project), `Warning:` lines with `--strict`, no `Error:` line, exits with 0 and
  writes the file in both runs, and the messages name the theme file and line of each template; plain sources with a
  theme give the report at the front matter of the first file.
- `PrintMarkLibrary_EmptyInput_BlankSource_GivesOneBlankPageAndNote` (`PrintMark-Lib-EmptyInput`): An empty source gives
  one valid blank page and a note.
- `PrintMarkLibrary_InvalidArguments_NullEmptyDuplicateAndBadOptions_ThrowArgumentExceptions`
  (`PrintMark-Lib-InvalidArguments`): No sources, a null source, repeated names, a missing output (a null stream, a
  stream that cannot be written, and a null or empty path), and invalid options are rejected with argument exceptions
  and nothing is written.
- `PrintMarkLibrary_ReadLog_ProjectAndPlainRuns_RecordEveryFileAndRefuseAnOutputOverOne` (`PrintMark-Lib-ReadLog`):
  Through the public API, a project and a plain compilation of a document that includes a file, shows a picture, draws a
  chart from a data file, and uses a theme that extends another and a metadata file fill one read log each with those
  files (and a hard link of the include) and not with an unrelated file; the overload that writes a file refuses the
  include, the picture, the data file, the parent theme, and the hard link, each keeps its bytes, and an output at a new
  path is written.

### Project, Theme, Navigation, and Content Scenarios

The following scenarios, in `PrintMarkLibraryFeatureTests.cs`, verify the system requirements that arrived with
projects, themes, and navigation. Each writes a project or Markdown text, compiles it through the public API, and
reads the PDF file back.

- `PrintMarkLibrary_ProjectFile_PartsMetadataAndOutput_CompileInOrder` (`PrintMark-Lib-ProjectFile`): A project with a
  contents part, a body of a file and a pattern, and a revision history compiles to the file that the output template
  names; the parts follow each other in the listed order and the title is in the file. A project with an unknown key
  gives a diagnostic with the file and the line of the key.
- `PrintMarkLibrary_ProjectFile_PartOfEveryKindWithRunsAndTheme_CompileInOrder` (`PrintMark-Lib-ProjectFile`): A
  project with a cover, a contents part, a list of figures, a list of tables, a body with a figure and a table, a
  signatories part, a revision history, and a back cover, with a front run in Roman numerals and a main run, a theme
  file, and an output name, compiles to the named file of eight pages in the listed order with the labels
  `i,ii,iii,iv,1,2,3,4`; each generated part holds its content (the headings, the figure and table captions, the
  signer, and the revision), the cover and the back cover are empty pages, the footer is the one of the theme, and the
  accessibility checker reports nothing.
- `PrintMarkLibrary_OutputDirectory_SharedProjectAndHostFolder_WritesTheNamedFileOutsideTheContentScope`
  (`PrintMark-Lib-OutputDirectory`): a collection of a synthetic documentation repository imports a shared project that
  names the file from the metadata; with an output folder in another scratch folder (that does not exist) and a content
  scope that reaches only `docs`, the project loads without a diagnostic, compiling through a scope that may write there
  creates the folder and writes the file with the name of the shared project (and the title in its information); the
  same project without the folder is named beside the shared project.
- `PrintMarkLibrary_OutputDirectory_ProjectWithoutOutput_IsAnErrorAndNoFileIsNamed`
  (`PrintMark-Lib-OutputDirectoryNeedsOutput`): a Pandoc defaults file with a title and no `output`, and a list of
  Markdown files with a title override, loaded with an output folder, each have errors with a single `PM0012` error that
  says that the project has no `output`, no output path, and the folder is not created; compiling the project without an
  output path is an `ArgumentException`, so no file name is made from the title.
- `PrintMarkLibrary_OutputDirectory_WithExactOutputFile_IsRefused` (`PrintMark-Lib-OutputDirectoryWithOutput`): an exact
  output file together with an output folder is an `ArgumentException` that names `overrides`, and neither the folder
  nor the file is created.
- `PrintMarkLibrary_OutputDirectory_EmptyFolder_IsRefused` (`PrintMark-Lib-OutputDirectoryEmpty`): an empty and a
  white-space output folder are each an `ArgumentException` that names `overrides`, for `Load` and for `LoadFiles`.
- `PrintMarkLibrary_ProjectFile_BackCover_IsTheLastPageWithoutFurniture` (`PrintMark-Lib-ProjectFile`): A back-cover
  part is the last page of the document and has neither a header nor a footer.
- `PrintMarkLibrary_PandocImport_DefinitionAndTitle_CompileWithMetadata` (`PrintMark-Lib-PandocImport`): A Pandoc
  defaults file and its title file compile with the title, author, and language of the title file and numbered
  sections, and the key that has no meaning (`template`) is reported.
- `PrintMarkLibrary_PandocPathBase_DefaultsFileFolder_CompilesFromParentFolderDeterministically`
  (`PrintMark-Lib-PandocPathBase`): A defaults file with bare file names, loaded from the folder above it, compiles with
  the host choice of the folder of the defaults file and with the key `x-printmark: {base: defaults-file}`; the text is
  there, the structure is accessible, and the three files are identical byte for byte.
- `PrintMarkLibrary_PandocFrame_FullDocumentFromOneDefaultsFile_AccessibleAndDeterministic`
  (`PrintMark-Lib-PandocFrame`): One defaults file with a frame (a theme file, a cover, the body at the token, a
  revision history and signatories from its metadata, and the Pandoc table of contents) compiles to the parts in that
  order, with the title of the title file, the revision and the signer in tables, an accessible structure, and the same
  bytes on a second compilation.
- `PrintMarkLibrary_MetadataLayers_FrontMatterProjectAndOptions_WinInThatOrder` (`PrintMark-Lib-MetadataLayers`): The
  same title and author in the front matter, the project, and the options resolve to the value of the highest level,
  the resolved title is in the header and in the file properties, and the front matter is not printed.
- `PrintMarkLibrary_MetadataLayers_MetadataFile_WinsOverFrontMatterAndLosesToTheProject`
  (`PrintMark-Lib-MetadataLayers`): The metadata file is the level between the front matter and the project: the title
  that only the front matter gives is used, the document number that the front matter and the metadata file give is the
  one of the file, and the author that the metadata file and the project give is the one of the project, in the header
  and in the file properties.
- `PrintMarkLibrary_Signatories_MetaOverrides_SupplySignersFromCode` (`PrintMark-Lib-MetadataLayers`): A project whose
  metadata holds a placeholder approver shows it on the signatories page as written; the `Meta` override
  `approver.0.name` and `approver.0.role` replace the name and the role, and `approver.1.name` adds a second signer,
  with no diagnostic and the project file unchanged.
- `PrintMarkLibrary_Revisions_MetaOverrides_SetAppendOrRefuseFromCode` (`PrintMark-Lib-MetadataLayers`): A project with
  three revisions and a revisions part: the `Meta` overrides change the description of the second revision and append a
  fourth, and the file shows both with no diagnostic; an index past the end gives one PM0037 warning for the project
  file, the file keeps its three rows and does not show the value; a project with no revisions and the index 0 gets a
  one-row table; strict mode makes the report an error; and neither project file is changed.
- `PrintMarkLibrary_MetadataLayers_PlainSourcesFrontMatter_IsTheLowestLevel` (`PrintMark-Lib-MetadataLayers`): Plain
  sources (no project) whose front matter gives the title, the authors, the subject, the keywords, and the language are
  compiled without options and with a title and an author option; the front matter fills the file properties (the title
  of the later source wins), the options win where given and the rest still comes from the front matter, nothing of the
  front matter is printed in the body, and a heading that differs from the title does not become the title.
- `PrintMarkLibrary_PageCount_Result_IsTheNumberOfPagesOfTheFile` (`PrintMark-Lib-PageCount`): For a document of several
  pages, the page count of the result of the byte form and of the stream form is the number of pages that the file has.
- `PrintMarkLibrary_Themes_BuiltInThemeFileAndOverrides_LayerInThatOrder` (`PrintMark-Lib-Themes`): The same document
  compiled with no theme, with a theme file that sets the footer, and with the same theme file and an override of the
  footer shows the footer of the highest layer that names it, and keeps the running header of the built-in theme in all
  three.
- `PrintMarkLibrary_Themes_UnknownKeyAndInvalidValue_AreReportedWithFileAndLine` (`PrintMark-Lib-Themes`): A theme
  file with a misspelled section on line 2 and a size that is not a number on line 4 gives a warning with a hint for the
  unknown key and an error for the value, each with the theme file and its line, and the project cannot be compiled.
- `PrintMarkLibrary_Themes_InMemoryTheme_StylesPlainAndProjectCompiles` (`PrintMark-Lib-ThemeSources`): One theme given
  as text, with an A4 page, a custom font from a base folder, and a running header, is applied once to a compilation of
  a Markdown file through the options and once to a project through the overrides; both documents have the A4 page, the
  header text, and the custom font, no diagnostic is reported, the Markdown file and the project file are unchanged,
  and the theme leaves no file behind.
- `PrintMarkLibrary_PageTemplates_SampleTheme_DrawsFurnitureRulesAndMirroredFrame` (`PrintMark-Lib-PageTemplates`): The
  sample theme gives a mirrored footer "Page X of Y", a double rule under the header and a single rule above the footer,
  header text that swaps sides on left-hand pages, and a frame that moves with the gutter.
- `PrintMarkLibrary_PageTemplates_PartsUseTheirTemplatesAndCountTogether` (`PrintMark-Lib-PageTemplates`): A part with
  another template and a part with `start: next` start pages, the other parts use the default footer, and "Page X of Y"
  counts all parts.
- `PrintMarkLibrary_PageTemplates_LandscapeTemplate_GivesItsPartItsOwnMediaBox` (`PrintMark-Lib-PageTemplates`): A part
  with a landscape template gets a media box of 792 by 612 points between portrait pages, and its footer is centered on
  the wide page.
- `PrintMarkLibrary_PageTemplates_UnknownTemplateAndWidthMismatch_AreReported` (`PrintMark-Lib-PageTemplates`): A
  template that does not exist (`PM0023`) and a first-page template with another content width (`PM0021`) are reported
  with the name of the template, and the compilation does not succeed.
- `PrintMarkLibrary_HeaderFields_NamedFieldsAndAnyMetadataKey_AreSubstituted` (`PrintMark-Lib-HeaderFields`): A header
  with the title, document number, version, and date, a metadata key of the document, and a footer with the page
  numbers show the values of the document.
- `PrintMarkLibrary_HeaderFields_SectionField_FollowsLevelOneHeadings` (`PrintMark-Lib-HeaderFields`): The field
  `{section}` names the level-one heading of each of three pages.
- `PrintMarkLibrary_ConditionalFields_RevisionGroup_AppearsOnlyWhenTheFieldIsSet` (`PrintMark-Lib-ConditionalFields`): A
  header `H {docnumber}{? Rev {docrev}}` reads "H TBD00000 Rev B" for a document with a revision and "H TBD00000" for
  one without, and nothing is reported.
- `PrintMarkLibrary_ThemeConstants_OverridesMayChangeAndMetadataCannot` (`PrintMark-Lib-ThemeConstants`): A theme file
  that defines constants and a footer that shows them gives the constants in the file; the overrides of the project
  change one of them and the footer shows the new value; metadata (front matter and the metadata of the project) that
  holds the same names changes nothing and the footer still shows the constants, with a warning for the hidden key, and
  the accessibility checker reports nothing.
- `PrintMarkLibrary_ThemeConstants_FooterShowsTemplateIdentityBesideDocumentIdentity`
  (`PrintMark-Lib-ThemeConstantFields`): A footer cell of two lines with the document number and revision of the
  metadata on the first line and the template number and revision of the theme constants on the second line shows both
  identities on the page, the second on the line below the first, with no diagnostic above information, and the
  accessibility checker reports nothing.
- `PrintMarkLibrary_ThemeConstants_ReachFurnitureLayersWatermarkImagesAndConditions`
  (`PrintMark-Lib-ThemeConstantFields`): A theme with constants shows `{theme.name}` in a header cell, a footer cell, a
  text layer, and a watermark of the page, draws the picture that a constant names in the source of an image layer (a
  tall picture, 50 by 100 points in a square box), draws a layer whose condition reads a constant that is set and leaves
  out one whose condition reads a constant that is not defined (with an empty default), with no diagnostic above
  information and nothing from the accessibility checker.
- `PrintMarkLibrary_ThemeConstants_OutputName_ReadsConstantsAndNotMetadata` (`PrintMark-Lib-ThemeConstantOutputName`):
  The output name `{title}-{theme.site}-{theme.rev}.pdf` of a project with a theme file resolves to the constants of the
  file (`Doc-Plant-A-B.pdf`), to the constant that the overrides of the project change (`Doc-Plant-A-C.pdf`), and not to
  the values of the same names in the metadata of the project or the front matter.
- `PrintMarkLibrary_HeaderFooter_CellValign_BottomAlignsThePageNumber` (`PrintMark-Lib-CellAlignment`): A footer with a
  two-line left cell and a page number in the right cell aligned at the bottom shows the page number on the second
  line of the left cell, a footer without the alignment keeps the number on the first line, and the accessibility
  checker reports nothing.
- `PrintMarkLibrary_HeaderFooter_CellValign_TopMiddleBottomAndNone_PlaceTheCellOnEveryPage`
  (`PrintMark-Lib-CellAlignment`): For each of no alignment, top, middle, and bottom, a header and a footer with a
  two-line left cell and a one-line right cell on every page of a document of three pages put the one-line cell on the
  first line (no alignment and top give the same place), halfway between the two lines (middle), or on the second line
  (bottom), and the accessibility checker reports nothing.
- `PrintMarkLibrary_HeaderFooterGeometry_OffsetInsetAndAlign_PlaceRowRuleAndCells`
  (`PrintMark-Lib-HeaderFooterGeometry`): A header with a rule offset of 12 points, an inset of -10 points on the left
  and 20 points on the right, and a right-aligned two-line left cell puts the rule 9 points lower than the same header
  without the keys, from 62 to 520 on the page instead of from 72 to 540, starts the left cell at 62, ends the right
  cell at 520, lines up the second line of the left cell with the right edge of the first, and the accessibility checker
  reports nothing.
- `PrintMarkLibrary_HeaderFooterGeometry_FooterOffsetAndInset_PlaceRowRuleAndReserveSpace`
  (`PrintMark-Lib-HeaderFooterGeometry`): A footer with a rule offset of 40 points and an inset of 30 points on the left
  and -10 points on the right, in a document of several pages, puts the rule 37 points farther from the footer text than
  the same footer without the keys, from 102 to 550 on the page instead of from 72 to 540, starts the left cell at 102,
  ends the right cell at 550, on every page, keeps the last content line of every page above the rule, and ends the
  content of the first page higher than the plain footer does (the footer reserves the space of its offset).
- `PrintMarkLibrary_HeaderFooterGeometry_CellAlign_LeftCenterAndRight_AlignLinesInTheCell`
  (`PrintMark-Lib-HeaderFooterGeometry`): A header and a footer whose three cells have two lines each, aligned right
  (left cell), left (center cell), and center (right cell), line up the short second line with the right edge, the left
  edge, and the middle of the long first line of the cell, on both pages of the document, while the same cells without
  the key keep the alignment of their place (the left cell at its start, the right cell at its end).
- `PrintMarkLibrary_HeaderFooterGeometry_DefaultsRestated_IsByteIdenticalToNoKeys`
  (`PrintMark-Lib-HeaderFooterDefaults`): A theme that writes the default of every new header and footer key (rule
  offsets of 3 and 2 points on the header and the footer, insets of zero on both, and the alignment of the place of
  each cell) produces a file whose bytes equal those of the theme that writes none.
- `PrintMarkLibrary_CoverFurniture_InheritKeyword_ShowsHeaderAndFooterOnTheCover` (`PrintMark-Lib-CoverFurniture`): A
  cover template that inherits the body template and says `header: inherit` and `footer: inherit` shows the header and
  footer text of the body on the cover page, as the next page does, and the accessibility checker reports nothing.
- `PrintMarkLibrary_CoverFurniture_InheritKeyword_ShowsHeaderAndFooterOnTheContents` (`PrintMark-Lib-CoverFurniture`):
  The same words on the template of a contents part show the header and footer of the body on the contents page, and
  the same contents template without the words has no header or footer text, while the body page has both.
- `PrintMarkLibrary_CoverFurniture_WithoutKeyword_StillHasNone` (`PrintMark-Lib-CoverFurniture`): The same cover
  without the words has no header or footer text, while the body page has both.
- `PrintMarkLibrary_Toc_NoPageNumbersConnectorAndLevelIndent_AreApplied` (`PrintMark-Lib-TocPresentation`): A contents
  part of a theme with page numbers off, a green connector for levels 2 and 3, and indents of 30 and 60 points for
  those levels prints the entry "Alpha" with no leader and no page, the entries "└ Beta" and "└ Gamma" at 30 and 60
  points from the margin, keeps three links on the page, and the accessibility checker reports nothing; the same
  document with a plain theme prints a leader and the page number after "Alpha".
- `PrintMarkLibrary_Toc_NoPageNumbersAndConnector_ApplyToContentsAndListsOfFiguresAndTables`
  (`PrintMark-Lib-TocPresentation`): A contents part, a list of figures, and a list of tables over a document with a
  figure and a table whose long captions wrap, with page numbers off and a connector for level 2, print each wrapped
  list entry on lines that end with the last word of the caption (no leader and no digit), print "└ Beta" and no glyph
  in the lists, keep every line of the entries links that go to resolved destinations on the page of the caption, while
  the same document with the built-in look ends the last line of each list entry with a leader and the page label 4.
- `PrintMarkLibrary_Toc_DefaultsRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-TocDefaults`): A theme that writes
  the default of every new contents key (page numbers on, no connector, no transform, the indents that the step of the
  levels gives) and a project that writes `toc: true` on its parts produce, for a document with a contents part, a list
  of figures, and a list of tables, a file whose bytes equal those of the theme and project that write none.
- `PrintMarkLibrary_Toc_PartToc_False_OmitsRevisionHistory` (`PrintMark-Lib-TocExclusion`): A project with a content
  part, a second content part, a signatories part, and a revisions part, each with `toc: false`, lists only the first
  heading in the contents (the same project with `toc: true` lists all of them, also "Revision History"), keeps the
  other parts in the file and their headings in the outline, and the accessibility checker reports nothing.
- `PrintMarkLibrary_Toc_PartToc_False_KeepsFiguresTablesLinksAndOutline` (`PrintMark-Lib-TocExclusion`): A part with
  `toc: false` that holds a captioned table and figure is out of the contents, while the list of figures and the list of
  tables have the same text as when the part is listed, with links to resolved destinations on the pages of the
  captions, a link of another file reaches the heading of the part on its page, and the outline still holds it.
- `PrintMarkLibrary_TextTransform_Uppercase_AppliesToHeadingsContentsFurnitureAndCells` (`PrintMark-Lib-TextTransform`):
  A theme with uppercase styles for the first heading, the contents (title and entries), the furniture, the table, and
  the caption draws and extracts "CONTENTS", "ORCHARD NOTES" (in the contents and as the heading), the header "ORCHARD
  GUIDE", the cells "PIPPIN" and "FRUIT", and the caption "APPLE SIZES", leaves the paragraph "Mixed Case body." and the
  entry of the outline as written, tags the heading with its capitals, and the accessibility checker reports nothing.
- `PrintMarkLibrary_TextTransform_ParagraphsInlineAndCodeSpans_FollowTheStyleButNotCodeBlocks`
  (`PrintMark-Lib-TextTransform`): With `text-transform` uppercase or lowercase on the body style, the paragraph with
  emphasis, strong text, a code span, and a link, and the list item, are drawn, extracted, and tagged in capitals or in
  lower case (the code span follows the text around it, the link stays one link), while the digits, the list marker,
  the code block, the heading of a style without the key, and the entry of the outline are as written.
- `PrintMarkLibrary_TextTransform_Lowercase_AppliesToFurnitureAndTextLayerButNotLabelsOrOutline`
  (`PrintMark-Lib-TextTransform`): Lower-case heading, contents, and furniture styles draw "contents", "orchard notes",
  the header "orchard guide", the footer "rev b7 of guide", and the text layer "quiet lane guide" after their fields
  are expanded, while the page label that the contents print ("App-A"), the labels of the file (`I,App-A`), and the
  title of the outline entry are as written.
- `PrintMarkLibrary_TextTransform_SignatoryAndRevisionTables_FollowTheTableStyle` (`PrintMark-Lib-TextTransform`): With
  an uppercase table style the column headers of the signatories table ("NAME", "ROLE") and the header and cells of the
  revision history are in capitals, while the name of the signer and the group heading are as written.
- `PrintMarkLibrary_TextTransform_NotStated_DrawsEveryStyleAsWritten` (`PrintMark-Lib-TextTransform`): A document that
  states no transform draws the title and entry of the contents, the heading, the paragraph, the caption, the cells, and
  the header as written.
- `PrintMarkLibrary_TextTransform_Code_IsNotTransformed` (`PrintMark-Lib-TextTransform`): `text-transform` on the code
  style is one unknown-key warning with its line, and the code block is drawn as written.
- `PrintMarkLibrary_Tables_VerticalBordersAndOuterColor_DrawFrameAndColumnLines` (`PrintMark-Lib-TableBorderModes`): A
  table of four rows and three columns has no vertical line and five horizontal lines (the top, three between rows,
  and the bottom) by default; with `borders: vertical` it has sixteen vertical lines (the two of the frame and two
  between the columns on each of the four rows) and three horizontal lines (the top, under the header, the bottom),
  and an `outer-border-color` adds exactly one color to the page without changing the lines.
- `PrintMarkLibrary_Tables_BorderModes_DrawTheirPatternOnEveryRow` (`PrintMark-Lib-TableBorderModes`): For `horizontal`,
  `grid`, `box`, `vertical`, and `none`, the table of four rows and three columns has 5, 5, 3, 3, and 0 lines along the
  rows and 0, 16, 8, 16, and 0 lines along the columns.
- `PrintMarkLibrary_Tables_BorderModes_KeepTheFrameOnEveryPageOfALongTable` (`PrintMark-Lib-TableBorderModes`): A table
  of 90 rows in `box` and `vertical` mode has both sides of the frame on every page (and the lines between columns for
  `vertical`) on every row, and the lines along the rows are the top and the line under the header on every page and
  the bottom on the last page, with no line between rows.
- `PrintMarkLibrary_Tables_OuterBorderColor_ColorsTheFrameAndNotTheInnerLines` (`PrintMark-Lib-TableBorderModes`): With
  `outer-border-color`, the top and bottom lines and the two sides of every row have the frame color for `horizontal`,
  `grid`, `box`, and `vertical`, the line under the header keeps the header rule color, the lines between body rows and
  between columns keep the color of the lines between cells, and without the key the frame has the color of those lines.
- `PrintMarkLibrary_Tables_ValignPaddingStripeStartAndWidth_ArePlaced` (`PrintMark-Lib-TableCellLayout`): A table of
  two columns with a tall note next to a short cell, in a theme with `width: 50%`, `padding: [2, 4, 6, 8]`, and
  `stripe-start: odd`, is 234 points wide where the plain table is 468, starts its first column text at 8 points
  where the plain table starts it at 5, puts the short cell at the first note line for `top`, half the span of the
  note lines lower for `middle`, and at the last note line for `bottom`, shades the first body row (the plain
  table shades the second), and the accessibility checker reports nothing.
- `PrintMarkLibrary_Tables_CellLayout_ContinuesOnEveryPageOfALongTable` (`PrintMark-Lib-TableCellLayout`): A table of 90
  rows with two-line notes, `valign: middle`, `padding: [2, 4, 6, 8]`, `stripe-start: odd`, and `width: 60%` is 280.8
  points wide, starts its text at 8 points, shades exactly the odd rows by the number of the row over the whole table,
  and puts the one-line cell half a line above the second line of the note, on every page.
- `PrintMarkLibrary_Tables_Padding_OneTwoAndFourValues_ArePerSideAndReachGeneratedTables`
  (`PrintMark-Lib-TableCellLayout`): A padding of one, two, and four values puts the text of the first column 6, 10, and
  4 points from the left edge and the end of the right-aligned column 6, 10, and 2 points from the right edge, makes two
  body rows 12, 4, and 4 points farther apart than the lines (against 6 by default), and puts the header text of the
  table of the signatories and the first column of the revision history at the same distance from the left edge.
- `PrintMarkLibrary_LayoutFidelity_DefaultsRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-TableDefaults`):
  A theme that writes every table option at its default (borders `horizontal`, padding `[3, 5, 3, 5]`, `valign: top`,
  `stripe-start: even`, `width: 100%`, the frame color of the lines, and no transform) produces for a document with a
  table, a signatories part, and a revision history a file whose bytes equal those of the theme that writes none.
- `PrintMarkLibrary_LetterSpacing_Style_WidensLinesAndKeepsText` (`PrintMark-Lib-LetterSpacing`): A theme with a letter
  spacing of 0.5 points on the body (which the table follows), 0.1 em on the first-level heading, and 1 point on the
  footer text gives a paragraph, a table cell, a heading, and a footer text whose extent from the first glyph to the
  last is wider by the spacing of every character but the last (0.5 points, 0.1 times the heading size, 1 point), the
  same words on every page as for the same document without spacing, a line that stays inside the margins, and no
  finding of the accessibility checker.
- `PrintMarkLibrary_LetterSpacing_TableCells_AreWidened` (`PrintMark-Lib-LetterSpacing-TableCells`): A table style with
  1 point of letter spacing widens the cell "Pippin" and the header cell "Weight" by 5 points each (the spacing of every
  character but the last), leaves the words of the table as they are, and leaves nothing for the accessibility checker.
- `PrintMarkLibrary_LetterSpacing_Captions_AreWidened` (`PrintMark-Lib-LetterSpacing-Captions`): A caption style with 1
  point of letter spacing widens the caption of a table ("Apple sizes", 10 points) and of a figure ("The red square", 13
  points), leaves the words of the document as they are, and leaves nothing for the accessibility checker.
- `PrintMarkLibrary_LetterSpacing_ContentsEntries_AreWidened` (`PrintMark-Lib-LetterSpacing-Contents`): A contents part
  whose entry style has 1 point of letter spacing and whose title style has 2 points widens the entry "Alpha Grove" by
  10 points and the title "Contents" by 14 points, ends the entry inside the right margin (540 points), and leaves the
  words of the contents (without their leader dots) and the accessibility result as they are.
- `PrintMarkLibrary_LetterSpacing_HeaderAndFooter_AreWidened` (`PrintMark-Lib-LetterSpacing-HeaderFooter`): A furniture
  style with 1 point of letter spacing widens the header cell "Orchard Lane" by 11 points and the footer cell "Plot
  Notes" by 9 points, and leaves the body text exactly as wide as without the key.
- `PrintMarkLibrary_LetterSpacing_TextLayer_IsWidened` (`PrintMark-Lib-LetterSpacing-PageLayers`): A text layer of a
  page template whose style has 2 points of letter spacing is wider by 30 points (15 characters) than the same layer
  without it, with the same words in the file.
- `PrintMarkLibrary_LetterSpacing_Negative_TightensTheText` (`PrintMark-Lib-LetterSpacing-Negative`): A body style with
  -0.5 points of letter spacing makes a sentence of 23 characters 11 points narrower, puts more words of a long
  paragraph on a line (fewer lines than without the key), and leaves the words and the accessibility result as they are.
- `PrintMarkLibrary_LetterSpacing_WrappedLines_StayInsideTheMargins` (`PrintMark-Lib-LetterSpacing-Wrapping`): A long
  paragraph set with 2 points of letter spacing has more lines than the same paragraph without it, every line starts at
  or right of the left margin and ends at or left of the right margin (72 and 540 points), and the words are the same in
  the same order.
- `PrintMarkLibrary_LetterSpacing_JustifiedLines_ReachTheRightMargin` (`PrintMark-Lib-LetterSpacing-Justification`): A
  justified paragraph with 1.5 points of letter spacing has every line but the last ending at the right margin less the
  spacing after its last character (538.5 points, within 0.6 points), no line beyond 540 points, and a short last line.
- `PrintMarkLibrary_LetterSpacing_ExtractedText_IsUnchanged` (`PrintMark-Lib-LetterSpacing-Extraction`): A theme with
  letter spacing on the body, the first-level heading, and the furniture gives the same extracted text of the whole
  document, the same structure elements with their text, and the same outline titles as the theme without it, the
  sentence "Pear trees bloom early." can be found in the text, and the accessibility checker reports nothing.
- `PrintMarkLibrary_LetterSpacing_Code_KeepsItsGrid` (`PrintMark-Lib-LetterSpacing-Code`): With 1 point of letter
  spacing on the body, a code block has the same extent as without the key and the paragraph before it is 20 points
  wider.
- `PrintMarkLibrary_LetterSpacing_InlineCode_FollowsTheSurroundingText` (`PrintMark-Lib-LetterSpacing-InlineCode`): With
  1 point of letter spacing on the body, the code span "pear" in a sentence is 3 points wider (four characters) than
  without the key, and the words are the same.
- `PrintMarkLibrary_NumberGap_Headings_StartTextAtColumn` (`PrintMark-Lib-NumberGap`): With the gaps 36 and 52 points
  for the headings, the number of a first-level heading stands at the left margin (72 points) and its title 36 points
  from it, and the title of every second-level heading (numbers 1.1 to 1.10) starts 52 points from the margin.
- `PrintMarkLibrary_NumberGap_LongTitle_HangsAtTheColumn` (`PrintMark-Lib-NumberGap-Hanging`): A second-level title of
  thirty words with a gap of 52 points has more than two lines, and every line of it, the first and the hanging ones,
  starts 52 points from the left margin.
- `PrintMarkLibrary_NumberGap_ContentsEntries_StartTextAtColumn` (`PrintMark-Lib-NumberGap-Contents`): With the contents
  gaps 40 and 60 points, the title of a first-level entry starts 40 points from the margin and the titles of the
  second-level entries (also "1.10") start 14 plus 60 points from it.
- `PrintMarkLibrary_NumberGap_HeadingsAndOutline_AreReadAsBefore` (`PrintMark-Lib-NumberGap-ReadingOrder`): With gaps
  for the headings and the contents, the heading elements read "1 Alpha Grove" and the same texts as for the document
  without gaps, the bookmarks of the outline are those of the document without gaps, the text of the file is the same
  (apart from the leader dots of the contents), and the accessibility checker reports nothing.
- `PrintMarkLibrary_NumberGap_HeadingGapBelowMinimum_KeepsTheTitleClearOfTheNumber`
  (`PrintMark-Lib-NumberGap-HeadingMinimum`): With a heading gap of 1 point, the titles of the headings numbered 1.1,
  1.2, and 1.10 (one and two digits) start to the right of their numbers by more than a point and exactly where they
  start in the document without a gap, and the words of the file are the same.
- `PrintMarkLibrary_NumberGap_ContentsGapBelowMinimum_KeepsTheTitlesClearOfTheWidestNumber`
  (`PrintMark-Lib-NumberGap-ContentsMinimum`): With a contents gap of 1 point, the titles of the entries numbered 1.1,
  1.2, and 1.10 start in one column, which is one space of the entry font right of the widest number (1.10), closer by
  0.6 times the font size less one space than where the titles start in the document without a gap, and the words of the
  file are the same.
- `PrintMarkLibrary_TocNumberGap_BelowTheOldFloor_StartsTheTitleOneSpaceAfterTheWidestNumber`
  (`PrintMark-Lib-NumberGap-ContentsMinimum`): With a contents gap of 0 and sections numbered 1.1 to 1.10, the titles of
  the entries of the second level start exactly one space after the end of the widest number 1.10, the title of the
  first level one space after its number 1, the document without a gap starts the titles 0.6 times the font size after
  the widest number, and the accessibility checker reports nothing.
- `PrintMarkLibrary_InlineCode_AbsoluteSize_IsKeptWhateverTheSurroundingSize`
  (`PrintMark-Lib-InlineCodeAndListTypography`): A theme with an inline code size of 8 points sets the code span of a
  heading and of a paragraph at 8 points while the text around them keeps its size (the heading is larger than 8
  points), and the words are as they are.
- `PrintMarkLibrary_InlineCodeAndLists_SizeAndLineHeight_AreApplied` (`PrintMark-Lib-InlineCodeAndListTypography`,
  `PrintMark-Lib-InlineCodeAndListTypography-ListLineHeight`): A theme with an inline code size of 8 points and a list
  line height of 1.8 sets the code span of a heading and of a paragraph at 8 points while the text around them keeps its
  size (without the keys the code spans are 0.9 times the size around them), gives the wrapped lines of a list item a
  pitch of 11 times 1.8 points (11 times 1.45 without the key, which is also the line height of the paragraph above the
  list), and leaves the words of the document and the accessibility result as they are.
- `PrintMarkLibrary_InlineCode_Scale_FollowsTheSurroundingSize` (`PrintMark-Lib-InlineCodeAndListTypography-Scale`): A
  scale of 0.7 sets the code span of the heading and of the paragraph at 0.7 times the size of the text around it (two
  different sizes), the text around it keeps its size, and a document without the key sets them at 0.9 times.
- `PrintMarkLibrary_InlineCode_Color_IsTheColorOfTheCodeSpans` (`PrintMark-Lib-InlineCodeAndListTypography-Color`): An
  inline code color of `#1F4D2B` is the fill color of the glyphs of both code spans and of no glyph around them, and a
  document without the key draws a code span in the color of the text around it.
- `PrintMarkLibrary_InlineCode_Background_IsAPanelBehindTheCodeSpan`
  (`PrintMark-Lib-InlineCodeAndListTypography-Background`): An inline code background of `#E8EEF4` puts a panel of that
  color behind the code span "pear" (from its left edge to its right edge) and behind a code span inside a character
  style, and the same document without the key has no panel of that color, while the code span inside the character
  style stays on the panel of that style (`#EEF3FB`).
- `PrintMarkLibrary_ContentGap_RuleContentGap_MovesBodyUp` (`PrintMark-Lib-ContentGap`): Over three pages, a header and
  a footer rule with a content gap of 0 and of 14 points leave both rules where they were and put the first body line 3
  points nearer and 11 points farther from the header rule than the default of 3 points, and every body line stops above
  the footer rule by at least the gap.
- `PrintMarkLibrary_ContentGap_FooterRule_KeepsTheBodyAbove` (`PrintMark-Lib-ContentGap-Footer`): Over three pages, a
  footer rule with a content gap of 14 points keeps every body line above the footer rule by at least 14 points, leaves
  the footer rule where it was, and leaves the first body line of every page where it is without the key.
- `PrintMarkLibrary_TextFidelity_DefaultsRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-TextFidelityDefaults`): A
  theme that writes a letter spacing of 0 on every style that takes it, the scale and family of inline code, the body
  line height for the lists, a content gap of 3 points on the rules, the table layout with the built-in rows, row style,
  signer gap, rule line, and an empty text without placement for the signatories, and a character style that the
  document never names produces, for a document with a contents part, numbered headings, code spans, brackets and braces
  that are not spans, a list, a table, a code block, a header and footer with rules, and a signatories part, a file
  whose bytes equal those of the theme that writes none, and neither file has a character spacing operator.
- `PrintMarkLibrary_TextFidelity_ContentsNumberGapAtItsOwnColumn_IsByteIdenticalToNoKeys`
  (`PrintMark-Lib-TextFidelityDefaults-NumberGaps`): A theme with numbered headings and a contents number gap of two
  lengths, each the column that its level has without a gap (the widest number of the level, 1 and 1.10 here, and 0.6
  times the entry font size, computed from the font), produces, for a document with a contents part and sections up to
  the number 1.10, a file whose bytes equal those of the theme without the key. (A contents gap of 0 or 1 is not a
  default: it starts the titles one space after the widest number, which
  `PrintMarkLibrary_NumberGap_ContentsGapBelowMinimum_KeepsTheTitlesClearOfTheWidestNumber` proves by position.)
- `PrintMarkLibrary_TextFidelity_ContentsDefaultsRestated_IsByteIdenticalToNoKeys`
  (`PrintMark-Lib-TextFidelityDefaults-Contents`): A theme with numbered headings and the leader `.`, the indent 14, the
  page gap 6, and the connector none of the contents produces, for a document with a contents part and sections up to
  the number 1.10, a file whose bytes equal those of the theme without those keys. (A heading gap that states no more
  than the number needs puts the title where it is without a gap, which
  `PrintMarkLibrary_NumberGap_HeadingGapBelowMinimum_KeepsTheTitleClearOfTheNumber` proves by position; the number of
  such a heading is drawn as a column of its own, so that file is not asserted byte for byte.)
- `PrintMarkLibrary_TextFidelity_StackedDefaultsRestated_IsByteIdenticalToNoKeys`
  (`PrintMark-Lib-TextFidelityDefaults-StackedSignatories`): A theme with the stacked layout and every stacked key at
  its default (the four built-in row templates, row style `body`, signer gap 14, a rule line of 160 points with a drop
  of 1.5, color `#333333`, and width 0.75, and an empty text without placement) produces, for a signatories part with
  two signers (one without a role or a company) and an empty group, a file whose bytes equal those of the theme that
  states the layout only.
- `PrintMarkLibrary_TextFidelity_WithoutLetterSpacing_WritesNoCharacterSpacing`
  (`PrintMark-Lib-TextFidelityDefaults-NoCharacterSpacing`): A document with a heading, a span, a code span, and a code
  block has no character spacing operator on its page with no letter spacing and with a letter spacing of 0 (and the two
  files are equal byte for byte), and has one when a character style states 1 point.
- `PrintMarkLibrary_StackedSignatories_PartAndCoverLayer_HaveRowsLinesAnchorsAndNoAccessibilityIssues`
  (`PrintMark-Lib-StackedSignatories`, `PrintMark-Lib-StackedSignatories-Anchors`): A theme with the stacked layout,
  underscore lines, a bold blue label class, row templates with a span, two line tokens, `{name}, {role}`, and the
  company of the document, and a cover layer with rows of its own reads, in the part, "Authors Signed: Date: Ann Author,
  Writer Orchard Lane Cooperative ..." with the signer who has no role showing "Sam Second," with the comma of the
  template, has the anchors `\s1\` to `\s3\` and `\d1\` to `\d3\`, a division and a form element (the signature field)
  in the structure, no table, no underscore in any element, and a bold blue "Signed:"; the cover has the two signers of
  its approvers group with an underscore line of about 150 points each and the signature anchors only (its rows have no
  date line); the file has no diagnostic and no accessibility finding.
- `PrintMarkLibrary_StackedSignatories_RowTemplates_ExpandFieldsOfSignerAndDocument`
  (`PrintMark-Lib-StackedSignatories-RowTemplates`): Rows `[Name:]{.label} {name}, {role}` and `{company}`, a document
  company, and two signers (one with a role and a company, one with a name only) read "Approvers Name: Ann, Writer
  Signer Co Name: Bob, Document Co": the company of the signer wins over that of the document, a signer without it gets
  the company of the document, the label is bold and the name is not, and the accessibility checker reports nothing.
- `PrintMarkLibrary_Signatories_StackedGroupField_EverySigningLineBeginsWithItsGroup`
  (`PrintMark-Lib-SignatoryRowFields`, a theory of 0, 1, and 25 approvers): the project of issue 60 (one author, a theme
  with the rows `{group}  {signature-line:200pt}  Date {date-line:80pt}` and `{name}{?, {role}}{?, {company}}`, built
  with strict) has no diagnostic, one signing line for the author and one for each approver, the first beginning with
  `Author` and every other with `Approver` however many pages the approvers need, every approver once, and no
  accessibility finding.
- `PrintMarkLibrary_Signatories_RowFields_PdfAAndAccessibilityPassAndAreDeterministic`
  (`PrintMark-Lib-SignatoryRowFields`, a theory of the three PDF/A levels): the rows `{group} {index} (no. {n})` plus a
  line, with strict and a PDF/A level, give a valid file with no PDF/A or accessibility finding and no warning, the
  text `Author 1 (no. 1)`, `Approver 1 (no. 2)`, and `Approver 2 (no. 3)`, and the same bytes on a second run.
- `PrintMarkLibrary_Signatories_StackedUnknownField_IsInfoAndWarnsInStrictMode` (`PrintMark-Lib-SignatoryRowFields`):
  the row `{group.heading} ...` of the issue gives one `MissingField` note that names `{group.heading}` and a successful
  build, and with strict the same report is a warning and the build still succeeds (never an error).
- `PrintMarkTool_NativeProject_StackedSignatoryGroupField_StartsEveryLineAndReportsUnknownField`
  (`PrintMark-Lib-SignatoryRowFields`): the tool run with the command of issue 60 (`--file-access within --allow-root
  docs --strict`) exits with 0 and reports nothing, writes the same bytes twice, and has `Author`, `Approver`, and
  `Approver` before the anchors and `Date` of its three signing lines; with `{group.heading}` the strict run exits
  with 0, writes the file, and reports `PM0015` as a warning, and the run without `--strict` exits with 0 and reports
  `PM0015` as a note.
- `PrintMarkLibrary_SignatoriesLayerBox_IssueCover_EndsAtBottomStopsBelowTitleAndContinues`
  (`PrintMark-Lib-SignatoryLayerLimits`): the cover of issue 61 (a title, an approvals layer with `top: {below: title,
  gap: 12pt}`, `bottom: 66`, `height: auto`, and a Date layer above it; one author and twelve approvers; built with
  strict) has no diagnostic and no accessibility finding, its box ends at y 726 and starts below the title (150 + 60 +
  12), the title is above the box, the signers are inside the box, the Date line stands within 10 points above the box,
  there are a continuation page ("Approvals: (continued)") and the body page, and all 13 names are there once and in
  order.
- `PrintMarkLibrary_SignatoriesLayerBox_MaxHeight_LimitsTheBoxAndContinues` (`PrintMark-Lib-SignatoryLayerLimits`): the
  same cover with `bottom: 66` and `max-height: 300` has a box of at most 300 points ending at y 726 and every name once
  and in order over at least three pages.
- `PrintMarkLibrary_SignatoriesLayerBox_IssueCover_IsDeterministicPdfAAndAccessible`
  (`PrintMark-Lib-SignatoryLayerLimits`): the cover of the issue with PDF/A-3u gives the same bytes in two runs, no
  diagnostic, no accessibility finding, no PDF/A finding, and every name once and in order.
- `PrintMarkLibrary_SignatoriesLayerBox_BadLayerReferences_AreRefusedWithPM0012` and
  `PrintMarkLibrary_SignatoriesLayerBox_DisabledTarget_IsRefused` (`PrintMark-Lib-SignatoryLayerLimits`): projects whose
  theme has two layers above each other, three layers in a circle, a layer against itself, a layer against an id that
  does not exist, or against a layer that is disabled are refused with exactly one `PM0012` error with a line whose
  message names the layers (`a -> b -> a`, `a -> b -> c -> a`, `against itself`, `ghost`, or "disabled").
- `PrintMarkTool_NativeProject_SignatoriesLayerBottomAnchored_FitsContinuesAndRefusesACircle`
  (`PrintMark-Lib-SignatoryLayerLimits`): the tool run with the command of issue 61 (`--file-access within --allow-root
  docs --strict`) exits with 0 and reports nothing, writes the same bytes twice, has at least three pages, and prints
  all 13 names once and in order; a theme with two layers above each other makes the strict run exit with a non-zero
  code and report `PM0012` with `a -> b -> a` and the theme file and line.

  The requirement `PrintMark-Lib-SignatoryLayerNoLoss` is proved by its children: the tests of
  `PrintMark-PageLayerPainter-SignatoriesNoRoom` and `PrintMark-PageLayerPainter-ContinuationEdges` (see the
  verification of the Layout subsystem and of the PageLayerPainter unit).
- `PrintMarkLibrary_Signatories_Issue64Repro_HidesGroupHeadingsAndKeepsRowLabels`
  (`PrintMark-Lib-SignatoryGroupHeadings`): the project of issue 64 (one author and two approvers, a stacked theme with
  the rows `{group}  {signature-line:200pt} Date {date-line:80pt}` and `{name}{?, {role}}{?, {company}}`, built with
  strict) with `group-headings: false` has no diagnostic; the text has `Author` once and `Approver` twice (outside the
  names), no element of the tag tree has the text of a heading, the three lines that start with a label are drawn at a
  readable size (no invisible text), and there is no accessibility finding; with the headings on the labels are there
  twice for the first signer of each group.
- `PrintMarkLibrary_Signatories_GroupShowHeading_OverridesTheThemeForOneGroup` (`PrintMark-Lib-SignatoryGroupHeadings`):
  with the headings off and `show-heading: true` on the approvers, and with the headings on and `show-heading: false` on
  the authors, the build has no diagnostic and the label is printed once for the author and twice for the approvers.
- `PrintMarkLibrary_Signatories_HiddenHeadings_NoContinuedHeadingOnContinuationPages`
  (`PrintMark-Lib-SignatoryGroupHeadings`): sixty approvers with `repeat-headings: true` and hidden headings need at
  least three pages, no page holds "continued", every approver is there once and in order with the label in its row, and
  there is no diagnostic and no accessibility finding; the same document with the headings on does print
  `Approver (continued)`.
- `PrintMarkLibrary_Signatories_HiddenHeadings_IsDeterministicPdfAAndPdfUA` (`PrintMark-Lib-SignatoryGroupHeadings`, a
  theory of the three PDF/A levels): the hidden headings with strict and a PDF/A level give a valid file with no PDF/A
  or accessibility finding and no warning, and the same bytes on a second run.
- `PrintMarkTool_NativeProject_HiddenGroupHeadings_ExitsZeroInStrictModeAndPrintsRowLabelOnce`
  (`PrintMark-Lib-SignatoryGroupHeadings`): the tool run with the command of issue 64
  (`--file-access within --allow-root docs --strict`) and `group-headings: false` exits with 0 and reports nothing,
  writes the same bytes twice, and has `Author` once and `Approver` twice with the anchors and `Date` of the signing
  lines after the label; a `group-headings: sometimes` exits with a non-zero code and reports `PM0012`.
- `PrintMarkLibrary_Signatories_Issue65Repro_AlignsSigningLinesAndIndentsNameRows` (`PrintMark-Lib-SignatoryRowWidths`,
  a theory of two name rows): the project of issue 64 (one author and two approvers) with the theme of issue 65, built
  with strict, has no diagnostic (`{group:60pt}` is no unknown field); the three signing lines (rectangles of 200
  points) start at the same x on the page, the names (`Jane Doe, Lead Engineer, ACME` among them) start at the left
  edge for the row `{name}{?, {role}}{?, {company}}` and at the x of the line for `{gap:60pt}{name}...`, and there is no
  accessibility finding.
- `PrintMarkLibrary_Signatories_WidthRows_KeepAlignmentWhenFontOrSizeChanges` (`PrintMark-Lib-SignatoryRowWidths`, a
  theory of row styles of 8, 14, and 12 points bold, with `60pt` and `9ch`): the three lines start at the same x, the
  names under them start there too, and with `60pt` the label starts 60 points to the left of the line.
- `PrintMarkLibrary_Signatories_Issue65Repro_LongGroupLabel_WrapsInsideItsColumn` (`PrintMark-Lib-SignatoryRowWidths`):
  a group label of four words in a column of 60 points is in the file twice (once per signer of the group) with its
  words in order, on at least four lines that end inside the column, and the three lines start at the same x.
- `PrintMarkLibrary_Signatories_BadWidth_IsWarningWithoutStrictAndErrorWithStrict` (`PrintMark-Lib-SignatoryRowWidths`):
  the rows `{group:60xx}...` and `{gap:-5pt}{name}` give two `PM0016` warnings and a successful build without
  `--strict`, with every signer printed and no `PM0015`, and two errors and a failed build with it.
- `PrintMarkLibrary_Signatories_WidthRows_AreDeterministicPdfAAndPdfUA` (`PrintMark-Lib-SignatoryRowWidths`, a theory of
  the three PDF/A levels): rows with widths and a gap with strict and a PDF/A level give a valid file with four signing
  lines, no PDF/A or accessibility finding and no warning, and the same bytes on a second run.
- `PrintMarkLibrary_Signatories_PartWith40Approvers_WidthRows_NoSignerDropped` (`PrintMark-Lib-SignatoryRowWidths`): an
  author and forty approvers in a signatories part with the rows of issue 65 need at least three pages, every approver
  is there once and in order, the author once, the 41 signing lines start at the same x on every page, and there is no
  diagnostic and no accessibility finding.
- `PrintMarkTool_NativeProject_StackedRowWidths_AlignLinesAndFailStrictOnBadWidth` (`PrintMark-Lib-SignatoryRowWidths`):
  the tool run with the command of issue 65 (`--file-access within --allow-root docs --strict`) exits with 0 and reports
  nothing for the theme with `{group:60pt}` and `{gap:60pt}`, writes the same bytes twice, and has every signer with the
  role and the company; with `{group:60xx}` it exits with a non-zero code and reports `PM0016` with `--strict`, and
  exits with 0 with a warning that names `PM0016` (and not `PM0015`) and every signer without it.
- `PrintMarkLibrary_Signatories_Issue84Repro_RightAlignsLabelsAndKeepsLinesAligned` (`PrintMark-Lib-SignatoryRowAlign`):
  the project of issue 64 (one author and two approvers) with the theme of issue 84 (`{group:80pt:right}` before a
  signing line of 200 points), built with strict, has no diagnostic; the three signing lines start at the same x, the
  labels `Author` and `Approver` (read as the ink of the body size, without the invisible anchors) all end at that x
  although the first starts further right than the second, and there is no accessibility finding.
- `PrintMarkLibrary_Signatories_RowAlign_CenterAndDefault_PlaceTheLabelInItsWidth` (`PrintMark-Lib-SignatoryRowAlign`, a
  theory of `:center`, `:left`, and no word): the three lines start at the same x and each label stands in the 80 points
  before it with its middle in the middle (center) or at the left edge (left and no word), with no diagnostic.
- `PrintMarkLibrary_Signatories_RowAlign_WrappedLabel_IsAlignedLineByLine` (`PrintMark-Lib-SignatoryRowAlign`): a group
  label of four words in 60 points with `right` is in the file twice with every word in order, on at least four lines
  that all end at the x of the signing line, and there is no diagnostic.
- `PrintMarkLibrary_Signatories_BadAlignment_IsWarningWithoutStrictAndErrorWithStrict`
  (`PrintMark-Lib-SignatoryRowAlign`): the row `{group:80pt:middle}...` gives one `PM0016` warning and a successful
  build without `--strict`, with the three labels at the left edge of their width and the lines at the same x and no
  `PM0015`, and one error and a failed build with it.
- `PrintMarkLibrary_Signatories_RowAlign_AreDeterministicPdfAAndPdfUA` (`PrintMark-Lib-SignatoryRowAlign`, a theory of
  the three PDF/A levels): rows with `{group:80pt:right}`, a gap, and `{name:100pt:center}`, with strict and a PDF/A
  level, give a valid file with four signing lines, no PDF/A or accessibility finding and no warning, and the same bytes
  on a second run.
- `PrintMarkTool_NativeProject_StackedRowAlign_ExitsZeroAndFailsStrictOnBadWord` (`PrintMark-Lib-SignatoryRowAlign`):
  the tool run with the command of issue 84 (`--file-access within --allow-root docs --strict`) exits with 0 and reports
  nothing for the theme with `{group:80pt:right}`, writes the same bytes twice, and has both labels; with
  `{group:80pt:middle}` it exits with a non-zero code and reports `PM0016` with `--strict`, and exits with 0 with a
  warning that names `PM0016` and the labels without it.
- `PrintMarkLibrary_TitleStyles_Issue85Repro_CentersTheRevisionTitleAndKeepsItAHeading`
  (`PrintMark-Lib-PartTitleStyles`): the project of issue 85 (contents, figures, tables, a chapter, signatures, and
  revisions) with `h1` left, blue, and 20 points, `toc-title` centered and 14 points, and `revisions-title` centered,
  bold, and black, built with strict, has no diagnostic and six pages; the chapter is at the left margin at 20 points,
  the revision title is centered on the page at 20 points (from `h1`), the contents title is centered at 14 points, and
  without `revisions-title` the revision title is at the left margin; the title is an `H1` element, a bookmark, and an
  entry of the contents, the `H1` elements, the bookmarks, and the text of the contents page are those of the build
  without the key, and there is no accessibility finding.
- `PrintMarkLibrary_TitleStyles_NewNames_StyleTheirOwnPart` (`PrintMark-Lib-PartTitleStyles`): with `list-title` (12
  points, right), `list-of-tables-title` (9 points, left), and `signatories-title` (11 points, right), the list of
  figures title is at 12 points and ends at the right margin, the list of tables title is at 9 points at the left
  margin, the signatures title is at 11 points at the right margin, the revision title is still at 20 points on the
  left, the contents title is still at 14 points, the signatures title is an `H1` element, and there is no diagnostic
  and no accessibility finding.
- `PrintMarkLibrary_TitleStyles_FallbackRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-PartTitleStyles`): a theme
  with only `h1` and `toc-title` and the same theme with the five names stated at the style they fall back to give the
  same bytes, and the titles of both lists are centered at 14 points like the contents title, and the titles of the
  signatures and the revisions are at 20 points.
- `PrintMarkLibrary_TableAlign_Issue86Repro_CentersTheHeaderCells` (`PrintMark-Lib-TableAlignment`): the table
  `| Name | Value |` with a header fill theme, built with strict, has no diagnostic; with `header-align: center` the
  header cells are centered over their columns (against the widest cell of each column) while the data cells stay left,
  without the key the header cells are left, and there is no accessibility finding.
- `PrintMarkLibrary_TableAlign_Precedence_MarkdownWinsForDataAndHeaderAlignForHeaders` (`PrintMark-Lib-TableAlignment`):
  for a table with a centered, a right, an explicitly left, and an unmarked column and the theme `align: right` with
  `header-align: center`, the data cells are centered, right, left, and right, and all four header cells are centered;
  with `align: right` only the header cells follow their columns (centered, right, left, right).
- `PrintMarkLibrary_TableAlign_RevisionTable_ColumnAlignWinsAndUnsetFollowsTheStyle` (`PrintMark-Lib-TableAlignment`):
  the revision history of a project with columns `version` (right) and `description` (no alignment), `align: center`,
  and `header-align: left` has the version cells right aligned and the description cells centered, and both header
  cells at the left of their column.
- `PrintMarkLibrary_TableAlign_DefaultsRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-TableAlignment`): a table
  without a marker gives the same bytes with and without `align: left` and `header-align: left`.
- `PrintMarkLibrary_TableAlign_BadWord_IsPM0012AndFailsStrict` (`PrintMark-Lib-TableAlignment`, a theory of a lax and a
  strict load): `header-align: justify` is one `PM0012` error that names the key, and the project has errors.
- `PrintMarkLibrary_HeadingSuffix_Issue87Repro_ShowsTheSuffixInHeadingContentsAndBookmark`
  (`PrintMark-Lib-HeadingNumberSuffix`): the project of issue 87 (a table of contents and a body of `# One`, `## Two`,
  `### Three` with `format: "{1}.{2}.{3}"` and `suffix: [".", "", ""]`) built with strict has no diagnostic; the
  headings read "1. One", "1.1 Two", and "1.1.1 Three", the contents page shows "1.", "1.1", and "1.1.1" without a
  doubled point, the outline has the titles "1. One", "1.1 Two", and "1.1.1 Three", the heading elements of the tag tree
  have the same text, a reference reads "Section 1" and "Section 1.1", and there is no accessibility finding.
- `PrintMarkLibrary_HeadingSuffix_ShorterListAndDeeperLevel_StandAfterTheirOwnNumber`
  (`PrintMark-Lib-HeadingNumberSuffix`): a list of one text gives the point to level 1 only, `["", "", ")"]` gives a
  parenthesis to level 3 only, in the outline, the heading, and the contents, and the references stay bare.
- `PrintMarkLibrary_HeadingSuffix_Appendices_TakeTheSuffixOfTheirLevel` (`PrintMark-Lib-HeadingNumberSuffix`): with an
  appendix part the heading reads "Appendix A. Limits" and "A.1 Channel" and the outline has the same titles after the
  body titles.
- `PrintMarkLibrary_HeadingSuffix_NoSuffix_IsByteIdenticalToNoKey` (`PrintMark-Lib-HeadingNumberSuffix`): the theme
  without the key, with `suffix: []`, and with a list of empty texts give the same bytes, and the heading reads "1 One".
- `PrintMarkLibrary_HeadingSuffix_Output_IsDeterministic` (`PrintMark-Lib-HeadingNumberSuffix`): two builds of the same
  project give the same bytes.
- `PrintMarkLibrary_HeadingSuffix_WrongShape_IsAProjectFileProblem` (`PrintMark-Lib-HeadingNumberSuffix`, a theory of a
  text, a map, a list with a nested list, and seven entries): the project has errors and one `PM0012` error that names
  the key.
- `PrintMarkLibrary_Signatories_Issue66Repro_TitleOnEveryContinuationPage` (`PrintMark-Lib-SignatoryContinuationTitle`):
  the project and theme of issue 66 (a cover with the approvals box from 230 points to 66 points above the foot, one
  author and 40 approvers) built with strict has no diagnostic and at least four pages; the cover starts with the
  title of the cover and "Approvals: Authors", every page between the cover and the body page starts with "Approvals:
  (continued)" once (pages 2 and 3 of the issue, and the last), followed by "Approvers (continued)" on the third page,
  the body page has no "Approvals", the file has the continued title once in all but the cover and the body, the
  structure has it once as a paragraph, and there is no accessibility finding.
- `PrintMarkLibrary_Signatories_Issue66Repro_Cover40Approvers_EveryApproverOnceInOrder`
  (`PrintMark-Lib-SignatoryContinuationTitle`): the same file has `Approver 01` to `Approver 40` once each and in
  order, `Jane Doe` once, and 41 signing lines of 200 points.
- `PrintMarkLibrary_Signatories_Issue66Repro_HiddenGroupHeadings_TitleStillOnEveryContinuationPage`
  (`PrintMark-Lib-SignatoryContinuationTitle`): with `group-headings: false` every page that continues the layer
  starts with "Approvals: (continued)" followed by an approver and has no "Approvers" heading, and with a
  `continuation-title` of "Approvals, signatures" on the layer every page starts with that text and "Approvals:
  (continued)" is not in the file; neither build has a diagnostic.
- `PrintMarkLibrary_Signatories_TitleRepeat_IsDeterministicPdfAAndPdfUA` (`PrintMark-Lib-SignatoryContinuationTitle`, a
  theory of the three PDF/A levels): the cover of issue 66 with strict and a PDF/A level gives a valid file with no
  PDF/A or accessibility finding and no warning, the same bytes on a second run, and the title on the third page.
- `PrintMarkTool_NativeProject_CoverApprovalsRollover_RepeatsContinuationTitleOnEveryPage`
  (`PrintMark-Lib-SignatoryContinuationTitle`): the tool run with the command of issue 66
  (`--file-access within --allow-root docs --strict`) exits with 0 and reports nothing, writes the same bytes twice,
  has "Approvals: (continued)" at the start of every page between the cover and the body, none on the cover and none
  on the body page, and has the 40 approvers once each and in order.
- `PrintMarkLibrary_SignatoryContinuation_BoxedLayer_SignersStandAtTheSameXOnEveryPage`
  (`PrintMark-Lib-SignatoryContinuationBox`, in `PrintMarkLibrarySignatoryContinuationTests.cs`): a cover whose theme
  has a bordered, padded, bottom-anchored layer (30 points in from the left, 16 points of padding, a
  `continuation-title`) and 20 signers compiles strictly with no diagnostic and no accessibility finding, has the 20
  names once and in order at 118 points on every page, and the repeated title on every page between the cover and the
  body.
- `PrintMarkLibrary_SignatoryContinuation_BorderAndTitlePosition_AreInTheFile`
  (`PrintMark-Lib-SignatoryContinuationBox`): one stroked rectangle at the left edge of the box (102 points) is in the
  file on the cover and on every continuation page and not on the body page; with `continuation-border: none` it is on
  the cover only; with `continuation-title-position: above` the title stands at 102 points and inside the box at 118.
- `PrintMarkLibrary_SignatoryContinuation_InvalidTitlePosition_IsReported`
  (`PrintMark-Lib-SignatoryContinuationBox`): a `continuation-title-position` of `sideways` is an error that names the
  key, the theme file, and its line, and the project has errors.
- `PrintMarkLibrary_SignatoryContinuation_TitleAboveTheBox_StandsTheSameDistanceAboveItOnEveryPage`
  (`PrintMark-Lib-SignatoryContinuationBox`): with 60 signers and `continuation-title-position: above` the box stands
  the same distance below the title on every continuation page (at least three), and the build is strict and clean.
- `PrintMarkLibrary_SignatoryEmptyRows_EmptyGroup_LinesUpWithTheSignerWithoutAnAnchor`
  (`PrintMark-Lib-SignatoryEmptyRows`, in `PrintMarkLibrarySignatoryContinuationTests.cs`): a signatories part with one
  signer and a group without signers whose theme has the rows
  `{group:99pt:right}{gap:20pt}{signature-line:160pt} {date-line:60pt}` and the empty rows
  `{group:99pt:right}{gap:20pt}{empty}` compiles strictly with no diagnostic, gives the same bytes twice and no
  accessibility finding, ends "Approver:" at 171 points (72 + 99) with "N/A: not needed" starting where the signing line
  of the signer starts, and has one signature anchor and one date anchor, for the signer only.
- `PrintMarkLibrary_StackedSignatories_Lines_AreRulesOrUnderscoresOfTheStatedLength`
  (`PrintMark-Lib-StackedSignatories-Lines`): For the rows `{signature-line:120pt} {date-line:5cm}`, `{signature-line}`,
  and `{signature-line:20ch}` the rule style draws four rules of 120, 141.7, and 160 points and one of 20 underscore
  widths of the row font, and the underscore style draws no rule and rows of underscores whose counts are those lengths
  divided by the width of an underscore to the nearest character, and exactly 20 for `20ch`.
- `PrintMarkLibrary_StackedSignatories_RowsWithoutValues_AreLeftOut` (`PrintMark-Lib-StackedSignatories-OmittedRows`):
  With the rows `{name}`, `{role}`, and `{company}` and a signer gap of 20 points, three signers (all fields, a name
  only, a name and a role) give the lines "Ann Writer Acme Bob Cy Chair" after the headings, the three rows of the first
  signer a pitch apart, the next signer one pitch plus 20 points below the last row of the one before, and no space for
  a row that is left out.
- `PrintMarkLibrary_StackedSignatories_BlockThatDoesNotFit_MovesWholeToTheNextPage`
  (`PrintMark-Lib-StackedSignatories-PageBlocks`): Thirty signers with four rows each need three or more pages, and for
  every signer the name, the role, the company, and both anchors are on one page (a block that does not fit below the
  previous one is on the next page as a whole), and the accessibility checker reports nothing.
- `PrintMarkLibrary_StackedSignatories_BlockTallerThanAPage_SplitsWithoutLosingText`
  (`PrintMark-Lib-StackedSignatories-TallBlocks`): A signer with a note of 1500 words (more than two pages of lines) has
  the note continued over three pages where it stops fitting, with the words w1 to w1500 in order in the text of the
  pages (page footers aside), the row after the note ("Writer") on the last page, and no diagnostic.
- `PrintMarkLibrary_StackedSignatories_Anchors_AreOnTheLinesOfEachSigner` (`PrintMark-Lib-StackedSignatories-Anchors`):
  With the anchors `\sig{n}\` and `\dat{n}\`, three signers have each of the six anchors exactly once, in signer order,
  the first signature anchor starts at the left end of the first rule, no anchor is in the structure, and the same
  document with `enabled: false` has no anchor of either pattern.
- `PrintMarkLibrary_SignatureFields_StackedLayout_AreAboveTheLinesAndAccessible`
  (`PrintMark-Lib-StackedSignatories-SignatureFields`): With a rule line and with an underscore line a stacked part with
  signature fields writes three fields of the height of the theme named `Signature1` to `Signature3`, reads "Person 1
  Role Person 2 Role Person 3 Role" in the structure without the lines or anchors (six drawn rules in the rule style),
  has the anchors, and has no diagnostic and no accessibility finding.
- `PrintMarkLibrary_StackedSignatories_WideRow_ShortensItsLines` (`PrintMark-Lib-StackedSignatories-LineShortening`): A
  row with lines of 400 and 200 points in a block 468 points wide draws two rules that are shorter than asked, in the
  proportion 2 to 1, with the last ending at the right margin (540 points), and no diagnostic.
- `PrintMarkLibrary_StackedSignatories_RowWiderThanTheBlock_IsReported`
  (`PrintMark-Lib-StackedSignatories-RowOverflow`): A row whose text is wider than the block without its line gives
  exactly one diagnostic above information, a warning `PM0032` that names the row and says it is wider than the block,
  and the text of the row is on the page.
- `PrintMarkLibrary_StackedSignatories_Structure_HasTheRowsInReadingOrderAndNoLines`
  (`PrintMark-Lib-StackedSignatories-Structure`): Two signers (a name and a role, and a name only) with an underscore
  line row, a name row, and a role row have two division elements and paragraphs "Ann", "Writer", and "Bob" in that
  order, no element with an underscore or an anchor, no table, and no accessibility finding.
- `PrintMarkLibrary_StackedSignatories_WrongValues_AreReportedWithFileAndLine`
  (`PrintMark-Lib-StackedSignatories-WrongValues`): A theme with a layout that is neither table nor stacked, a row with
  a line length of 0 characters, an empty row, a row with an undefined class, a negative signer gap, a line style that
  is neither rule nor underscore, a line length of 0, a drop of 99, an empty-text alignment that is not an alignment, a
  negative inset, and one empty-text column gives eleven errors `PM0012`, each with the theme file and the line of its
  value (lines 3, 5, 6, 7, 8, 10, 11, 12, 14, 15, and 16), and an empty list of rows is one error at line 3 of its file.
- `PrintMarkLibrary_StackedSignatories_TableLayout_IsUnchangedByTheStackedKeys`
  (`PrintMark-Lib-StackedSignatories-TableLayout`): A theme with `layout: table` and non-default rows, row style, signer
  gap, and line style, length, and drop produces, for a signatories part, a table in the structure and a file whose
  bytes equal those of the theme that states none of them.
- `PrintMarkLibrary_SignatoryEmptyText_AlignAndColumns_PlaceTheText` (`PrintMark-Lib-SignatoryEmptyText`): An empty
  group with `"[None]{.ph} needed"` is at the left edge of the block without a setting, ends 20 points from the right
  edge when it is aligned right with that inset, lies between the text of the role and signature columns when it names
  them, and is centered in the block less an inset of 40 points in the stacked layout, with the span kept and no
  accessibility finding.
- `PrintMarkLibrary_SignatoryEmptyText_TableLayoutCenter_IsCenteredInsideTheInsets`
  (`PrintMark-Lib-SignatoryEmptyText`): In the table layout an empty group aligned to the center with an inset of 20
  points on the left and 60 on the right has the middle of its text in the middle of the block less those insets, its
  text starts right of the left inset and ends left of the right inset (within the 468 points of the block), the same
  group without a setting starts at the left edge of the block, and the accessibility checker reports nothing.
- `PrintMarkLibrary_CharacterStyles_HeadingsParagraphsAndListItems_ApplyTheirClass` (`PrintMark-Lib-CharacterStyles`): A
  heading, a paragraph (also inside strong text), and a list item with spans of an italic blue class, a bold class, and
  a capitals class at 85 percent of the size read "Notes ON spans", "Fill the field in bold nested now.", and "A list
  item here" without a marker, draw "ON" at 85 percent of the heading size, the italic class in blue italic glyphs (bold
  italic inside strong text), the bold class in bold glyphs, the text around them unchanged, give a heading and a
  paragraph element with those words in the structure, and leave nothing for the accessibility checker.
- `PrintMarkLibrary_CharacterStyles_TableCells_ApplyTheirClass` (`PrintMark-Lib-CharacterStyles-TableCells`): A table
  with the cells `[Pippin]{.label}` and `[120]{.ph} g` draws "Pippin" bold, "120" in blue and not the "g" after it,
  reads the cells "Pippin" and "120 g" in the structure without a marker, and leaves nothing for the accessibility
  checker.
- `PrintMarkLibrary_CharacterStyles_Captions_ApplyTheirClass` (`PrintMark-Lib-CharacterStyles-Captions`): The caption of
  a table `Apple [sizes]{.label}` and of a figure `Red [square]{.label} here` read "Table 1: Apple sizes" and "Figure 1:
  Red square here" without a marker, with "sizes" and "square" in bold glyphs and the other words of the captions not,
  and the file has no accessibility finding.
- `PrintMarkLibrary_CharacterStyles_HeaderAndFooterCells_ApplyTheirClass`
  (`PrintMark-Lib-CharacterStyles-HeaderFooterCells`): A header cell `[Document: ]{.label}{docnumber}` and a footer cell
  `{company} - [draft]{.caps}` on a furniture style of 9 points read "Document: HL-100" and "Acme - DRAFT" with no
  marker, draw the label in bold glyphs and the number not, draw all of the header text at 9 points and the capitals at
  85 percent of it (7.65 points), draw "Acme" and "DRAFT" in the same color, keep the furniture out of the structure
  elements, and leave nothing for the accessibility checker.
- `PrintMarkLibrary_CharacterStyles_TextLayers_ApplyTheirClass` (`PrintMark-Lib-CharacterStyles-TextLayers`): A text
  layer `Layer [text]{.ph} and [more]{.label}` reads "Layer text and more" with no marker, draws "text" in blue and
  "more" in bold glyphs and "Layer" in neither, and leaves nothing for the accessibility checker.
- `PrintMarkLibrary_CharacterStyles_SignatoryTexts_ApplyTheirClass` (`PrintMark-Lib-CharacterStyles-SignatoryTexts`): A
  theme title `[Approval]{.label} sheet`, a group heading `[Authors]{.label} here`, and an empty text `[None]{.dim} yet`
  give a level-1 heading element that reads "Approval sheet", "Approval" and "Authors" in italic blue glyphs and "sheet"
  and "here" not, and "None" in italic glyphs, with no marker in the text of the file; a part that states the title
  `[Sign]{.label} off` gives a heading that reads "Sign off" with "Sign" styled and "off" not; a part title with a class
  that the theme does not define (`[Oops]{.ghost} off`) gives exactly one diagnostic above information, a warning
  `PM0036` that names the class, and a heading that reads "Oops off" without the style.
- `PrintMarkLibrary_CharacterStyles_MarkdownFurnitureAndLayers_MixStylesInLine`
  (`PrintMark-Lib-CharacterStyles-MixedStyles`, `PrintMark-Lib-CharacterStyles-Panels`): A theme with a bold label
  class, a tinted italic class on a panel, and a capitals class at 85 percent of the size with a spacing sets spans in a
  heading, a paragraph (also inside strong text), a table cell, the cells of the header, and a text layer in the font,
  color, size, and spacing of their classes (the glyphs of the file say so), draws the three panels (paragraph, header,
  and layer) behind their text, reads in the structure as "Fill the field in bold nested now and keep {title} braces."
  with no marker, and leaves nothing for the accessibility checker.
- `PrintMarkLibrary_CharacterStyles_Panels_AreDrawnBehindTheText` (`PrintMark-Lib-CharacterStyles-Panels`): A span with
  a panel and, inside it, a span of a class with `background: none` draw a panel behind the text before and after the
  inner span, none behind the inner text, and none behind the plain words after the span.
- `PrintMarkLibrary_CharacterStyles_Spans_PdfUa_ReadingOrder` (`PrintMark-Lib-CharacterStyles-ReadingOrder`): A
  justified document with spans in a paragraph, a list item, and a table cell reads, in the extracted text and in the
  structure elements, exactly as the same document without markers, draws bold glyphs and writes character spacing for
  the spans, and leaves nothing for the accessibility checker.
- `PrintMarkLibrary_CharacterStyles_LookAlikes_StayText` (`PrintMark-Lib-CharacterStyles-LookAlikes`): A paragraph with
  a bracket, braces, and `{title}`, and one with an empty pair of brackets, a space before the braces, a class `.1x`,
  and an escaped bracket read exactly as written (with the backslashes of the escapes gone), no glyph of the page is
  bold, no diagnostic above information is reported, and the accessibility checker reports nothing.
- `PrintMarkLibrary_CharacterStyles_UnknownClass_IsReported` (`PrintMark-Lib-CharacterStyles-UnknownClass`): Two spans
  of a class that the theme does not define in a paragraph are one warning (`PM0036`) with the file and line of the
  paragraph and are drawn as plain text beside a span of a defined class, which is bold.
- `PrintMarkLibrary_CharacterStyles_UnknownClassInTheme_IsAnErrorWithFileAndLine`
  (`PrintMark-Lib-CharacterStyles-UnknownClassInTheme`): A theme that names an undefined class in a group heading of the
  signatories (line 7), in a header cell (line 11), and in a footer cell (line 13) gives three errors `PM0012`, each
  with the theme file and the line of its text.
- `PrintMarkLibrary_MaintenanceProcedureSample_Compile_ShowsTheTextFidelityFeatures`
  (`PrintMark-Lib-MaintenanceProcedureSample`): The project `samples/maintenance-procedure` of the repository, compiled
  as the command line tool compiles it, gives no diagnostic above information and no accessibility finding, seven
  division elements for the signer blocks (two on the cover, five on the last page) with the anchors `\s1\` to `\s5\`
  and no underscore in any element, a bold label "Document:" in the header, the capitals "UNCONTROLLED WHEN PRINTED" in
  the footer of each of the seven pages, a first heading 18 to 21 points under the rule of the header (the space before
  the heading, with a content gap of 0), and the titles of the contents entries 30, 14 plus 40, and 28 plus 50 points
  from the left margin for the levels 1, 2, and 3.
- `NavigationSubsystem_SampleProject_ControlledForm_ShowsTheHouseLook` (`PrintMark-Lib-ControlledFormSample`; in
  `Navigation/SampleProjectTests.cs`): The project `samples/controlled-form` of the repository, compiled with strict
  rules, gives no diagnostic above information and no accessibility finding; the chapter "Purpose" reads "1. Purpose" at
  the left margin, "1.1 Scope" and "1.1.1 What counts as a change" follow, the reference reads "see Section 4", the
  contents and the outline show "1." and "4. Records" without a doubled point, the titles "Contents", "Revision
  History", and "Signatures" are bold and centered on the page, the header "Changes" of the table ends before the right
  aligned numbers of its column and "Role" starts after the start of its data, and the labels "Prepared by:",
  "Reviewed by:", and "Approved by:" end at one place inside the 90 point field before the signing lines.
- `PrintMarkTool_ControlledFormSample_Strict_ExitsZeroAndIsReproducible` (`PrintMark-Lib-ControlledFormSample`; in the
  tool tests): The command line tool compiles `samples/controlled-form/printmark.yaml` with `--strict` to a file of six
  pages with exit code 0 and no diagnostic on standard error, two builds give the same bytes, and the text and the
  outline show "1. Purpose", "1.1 Scope", and "1.1.1 What counts as a change".
- `PrintMarkLibrary_TocConnectorLine_Contents_DrawHairlinesAndNoGlyph` (`PrintMark-Lib-TocConnectorLine`): With a
  connector of the style line, 1 point wide and 10 points long, for the second level, a contents of one chapter, two
  sections, and one subsection has two ticks of 10 by 1 point and two stems 1 point wide, all at the left edge of the
  second level (the margin plus the indent 14), the tick 0.26 times the font size above the baseline of its entry, the
  lower edge of the last stem at the lower edge of its tick (the first stem runs on to the second), and each stem
  starting at or below the end of the line above and above the top of its own entry. The title of a second-level entry
  starts 10 points after the indent, the titles of the other levels where they were, no corner glyph is in the text, and
  the accessibility checker reports nothing.
- `PrintMarkLibrary_TocLeaderSpacing_Contents_DrawsTheDotsAtTheStatedPitchEndingTogether`
  (`PrintMark-Lib-TocLeaderSpacing`): With the leader `{glyph: ".", spacing: 0}` the dots of each of the four entries
  are exactly one dot advance apart, with a spacing of 6 points they are 6 points apart, and in both files the last dot
  of every entry ends 6 points before the widest page label, which ends at the right edge; the tight leader holds more
  than one and a half times the dots of the leader of a theme without the key.
- `PrintMarkLibrary_StackedRowGap_Signers_OpenTheRowsByTheGap` (`PrintMark-Lib-StackedRowGap`): With a row gap of 12
  points and the rows name, role, and company, the baselines of the rows of the first signer are 12 points farther apart
  than without the key, those of the second signer (who has no role) are 12 points and not 24 farther apart, the
  distance from the last row of a signer to the first row of the next is unchanged, the words are the same, and the
  accessibility checker reports nothing.
- `PrintMarkLibrary_SmallCaps_Styles_DrawCapitalsAtTheStatedSize` (`PrintMark-Lib-SmallCaps`): A heading in small
  capitals of the default size draws the capital letters of "Harbor Lights" at 14 points and the letters that were lower
  case at 80% of that; a body of 10 points with a size of 70% draws the letters that were lower case, but not the
  capital B, the digits, the spaces, or the full stop, at 7 points; a character style with 0.6 em draws "lens ring" at 6
  points and the words after it at the size of the body; the extracted text has the capitals; and the accessibility
  checker reports nothing.
- `PrintMarkLibrary_SmallCapsWrapping_Paragraph_NeverExceedsTheMargin` (`PrintMark-Lib-SmallCaps-Wrapping`): A paragraph
  of 70 words in small capitals (a case with the default alignment and a case justified) has at least four lines, none
  of which ends right of the content edge (540 points) or starts left of the margin; every line but the last of the
  justified paragraph ends at the content edge, and the words are in the text as capitals.
- `PrintMarkLibrary_KeepSpaceAtTop_Headings_KeepTheirSpaceAtTheTopOfAPage` (`PrintMark-Lib-KeepSpaceAtTop`): With a
  space before of 50 points on the first-level heading, a document whose second part starts on the next page puts the
  heading of each part exactly 50 points lower with `keep-space-at-top: true` than without the key (on page 1 and on
  page 2), the text below the first heading moves with it, the distance between a paragraph and the next heading in the
  middle of a page is the same in both files, the text is the same, and the accessibility checker reports nothing.
- `PrintMarkLibrary_TocConnectorLine_DefaultsRestated_IsByteIdenticalToNoKeys`,
  `PrintMarkLibrary_TocLeaderSpacing_DefaultsRestated_IsByteIdenticalToNoKeys`,
  `PrintMarkLibrary_StackedRowGap_DefaultsRestated_IsByteIdenticalToNoKeys`,
  `PrintMarkLibrary_SmallCaps_DefaultsRestated_IsByteIdenticalToNoKeys`, and
  `PrintMarkLibrary_KeepSpaceAtTop_DefaultsRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-FidelityPolishDefaults`):
  For a document with a contents part, numbered headings, a character style, a table with a caption, and a stacked
  signatories part, a theme that states the connector as `{style: glyph, glyph: "└"}` produces the same file, byte for
  byte, as the theme with the glyph only; the leader `"."` and `{glyph: "."}` the same file as no leader; `row-gap: 0`,
  the same as no row gap; `font-variant: normal` and `small-caps-size: 80%` (or `0.8em`) on the body, the headings, the
  contents, the table, the caption, the furniture, and a character style, the same as none; and
  `keep-space-at-top: false` on the styles with a space before, the same as none.
- `PrintMarkLibrary_FidelityPolish_DefaultsRestated_IsByteIdenticalToNoKeys` (`PrintMark-Lib-FidelityPolishDefaults`): A
  theme that states all of those defaults at once produces, for the same document, the same file, byte for byte, as a
  theme that states none of them.
- `PrintMarkLibrary_FidelityPolish_WrongValues_AreReportedWithFileAndLine` (`PrintMark-Lib-FidelityPolishWrongValues`):
  A theme file with the connector style `curve`, a leader spacing of 3 em, a row gap of 300, the font variant
  `tiny-caps`, a small capitals size of 40%, and `keep-space-at-top: maybe` gives six errors `PM0012` with the theme
  file and the lines 4, 5, 7, 9, 10, and 11, and the project cannot be compiled; `font-variant` on the style `code` and
  `keep-space-at-top` on the style `caption` give two warnings `PM0013` with the lines 12 and 13; and a theme with the
  keys at valid values compiles without a finding and prints the body in capitals.
- `PrintMarkLibrary_PageNumbering_PageRuns_WriteLabelsAndCountPerRun` (`PrintMark-Lib-PageNumbering`): A cover and a
  preface in lower Roman numerals and a body in Arabic numerals give the labels `i,ii,1,2` in the file and "Page X of Y"
  counted per run.
- `PrintMarkLibrary_PageNumbering_PrefixStartAndRestart_ShapeTheLabels` (`PrintMark-Lib-PageNumbering`): A start value,
  a prefix with upper-case letters, and a restart give the labels `5,6,App-A,App-B,App-A`.
- `PrintMarkLibrary_PageNumbering_NoPageRuns_NoLabels_CoverCountsAsPageOne` (`PrintMark-Lib-PageNumbering`): Without
  page runs no page labels are written and the cover counts as page 1.
- `PrintMarkLibrary_PartTemplates_StartRecto_InsertsCountedBlankVerso` (`PrintMark-Lib-PartTemplates`): A part that
  starts on a right-hand page after a part that ends on one gets a blank left-hand page that has no furniture and counts
  as a page.
- `PrintMarkLibrary_PartTemplates_StartVerso_FirstPart_GetsBlankPageInFront` (`PrintMark-Lib-PartTemplates`): A first
  part that asks for a left-hand page starts on page 2 behind a blank page.
- `PrintMarkLibrary_PartTemplates_BlanksSkip_BlankPageTakesNoNumber` (`PrintMark-Lib-PartTemplates`): With
  `blanks: skip` the inserted blank page has no label and is not counted.
- `PrintMarkLibrary_PartTemplates_EachFile_MakesOnePartPerFileWithBlankVersos` (`PrintMark-Lib-PartTemplates`): With one
  part per file, every file starts on a right-hand page behind a blank page, and the fields of the part are in each
  header.
- `PrintMarkLibrary_Tables_PipeTable_IsTaggedWithHeaderAndDataCells` (`PrintMark-Lib-Tables`): A pipe table of 150 rows
  continues over pages; the structure has one table with two header cells and every data cell once, the header is
  repeated on the next page as decoration, and the accessibility checker reports nothing.
- `PrintMarkLibrary_Tables_GridTableColumnSpan_IsOneCellInTheStructure` (`PrintMark-Lib-Tables`): A grid table with a
  cell that spans two columns has that cell once among its data cells, next to its header cells, and no diagnostic.
- `PrintMarkLibrary_Tables_EqualDashSeparator_UsesContentWidths` (`PrintMark-Lib-Tables`,
  `PrintMark-TableLayouter-ContentWidths`): The two tables of the issue with separator rows of equal dashes compile with
  no diagnostic, the second table's identifiers are on one line each and the long review ID of the first breaks only
  after its hyphens (it costs the title column lines), "Failed" starts less than 15 % of the text width after "Passed"
  (the numeric columns are narrow), the output is the same on a second run, and the accessibility checker reports
  nothing.
- `PrintMarkLibrary_TableRowSpans_RowSpan_FallsBackToOneRowAndReportsInfo` (`PrintMark-Lib-TableRowSpans`): A grid table
  whose first cell spans two rows has every cell once, and exactly one information (`PM0001`) names the source and the
  line.
- `PrintMarkLibrary_Images_PngFigure_IsTaggedWithAlternativeTextAndCaption` (`PrintMark-Lib-Images`,
  `PrintMark-Lib-FigureCaptions`): A picture next to the Markdown file is a numbered figure with its caption; a picture
  that is missing is reported with its file and line and replaced by text.
- `PrintMarkLibrary_Images_RasterAndVectorFigures_AreEmbeddedWithCaptionsAndAlternativeText` (`PrintMark-Lib-Images`,
  `PrintMark-Lib-FigureCaptions`): A PNG, a JPEG, an SVG picture, and a picture with neither alternative text nor title,
  each in a paragraph of its own, give three images in the file (the PNG, the JPEG, and the decorative picture; the SVG
  is a vector drawing with no image object), three figures with their alternative text and the numbered captions "Figure
  1" to "Figure 3", and the fourth picture is decoration without a caption.
- `PrintMarkLibrary_Images_PageSlideAndModelFigures_AreDrawnTaggedAndNothingIsReported` (`PrintMark-Lib-PictureKinds`):
  A page of a PDF file, a slide, a page of a Visio drawing, and an OpenSCAD model, each chosen by the fragment of its
  address, give four images in the file, four figures with their alternative text and the numbered captions "Figure 1"
  to "Figure 4", no diagnostic, and an accessibility check that reports nothing.
- `PrintMarkLibrary_PictureOptions_ReproOfTheIssue_AppliedAndDeterministicInAStrictPdfAProject`
  (`PrintMark-Lib-PictureOptions`): A strict PDF/A-3u project with the five pictures of the issue (a chart with and
  without `param-cutoff=4`, a diagram with `theme=dark`, with `scale=0.5`, and with the fragment `#theme=dark`) gives no
  diagnostic, no PDF/A or accessibility finding, five figures, a file that differs from the same pictures without their
  options, and the same bytes when compiled again.
- `PrintMarkLibrary_PictureOptions_OptionThatDoesNothing_WarnsAndFailsAStrictProject`
  (`PrintMark-Lib-PictureOptionsReported`): An attribute that nothing reads, a theme on a page of a PDF file, a page on
  a diagram, an unknown attribute of a fence, and a chart parameter on a picture in a line of text are one `PM0044`
  warning with the file and the line in a project that is not strict (the document is written), and an error that fails
  the build in a strict project.
- `PrintMarkLibrary_PictureOptions_SizeWithScale_IsAPictureThatCannotBeDrawn` (`PrintMark-Lib-PictureOptionsReported`):
  A size together with a scale is the warning `PM0025`, no image is drawn, and the line that names the image is written.
- `PrintMarkLibrary_PictureOptions_DpiOnAPdfPage_SetsThePixelsNotTheSizeAndIsDeterministic`
  (`PrintMark-Lib-PictureOptions`): A strict PDF/A-3u project with `![Page](spec.pdf){page=1 dpi=96 width=2in}` gives no
  diagnostic, no PDF/A or accessibility finding, one figure, an image 192 pixels wide (384 at `dpi=192`, and the 600 of
  the figure style without it, or with `dpi=300`, which is the same file), the same placed size for all of them, and
  the same bytes when compiled again.
- `PrintMarkLibrary_PictureOptions_DpiWithWidthOnAVisioPage_SetsThePixelsNotTheSizeAndIsDeterministic`
  (`PrintMark-Lib-PictureOptions`, a theory of a `.vsdx` and a `.vsdm` file): a strict PDF/A-3u project with
  `{page=1 dpi=96 width=2in}` on a Visio page gives no warning, no `PM0044` or `PM0025`, and no PDF/A or accessibility
  finding, an image 192 pixels wide (384 at `dpi=192`), the same placed size of 144 points with either value and
  without the option, a different file for the other value, and the same bytes when compiled again.
- `PrintMarkLibrary_PictureOptions_DpiThatCannotBeUsed_WarnsAndFailsAStrictProject`
  (`PrintMark-Lib-PictureOptionsReported`): A `dpi` of 35, 1201, or `abc` on a PDF page, and a `dpi` on a PNG file or a
  diagram, are one `PM0044` warning that names the value in a project that is not strict (the document is written), and
  an error that fails the build in a strict project.
- `PrintMarkLibrary_WideFigures_WideSvg_EveryFileAccess_IsDrawnAsVectors` (`PrintMark-Lib-WideFigures`, in
  `PrintMarkLibraryWideFigureTests.cs`): The three figures of the issue (a 12000 by 600 SVG with a marker and a label
  filter, with no width, with a width of 600 pixels, and with the full width) are drawn as vectors with no diagnostic,
  no image object, and the label three times as text, with files from a trusted scope, a scope that confines file access
  (within and block), memory, memory over a scope, and memory alone through the overload that returns the bytes.
- `PrintMarkLibrary_WideFigures_WideDiagram_NoResolver_IsDrawnAsVectors` (`PrintMark-Lib-WideFigures`): A diagram of 120
  boxes in a row, written in the Markdown and compiled with no resolver, is drawn as vectors with no diagnostic.
- `PrintMarkLibrary_WideFigures_WideSvgWithPattern_EveryFileAccess_PixelsAtThePlacedWidth`
  (`PrintMark-Lib-WideFiguresPixels`): The same three figures with a pattern (so that they are pixels) are images of
  1950, 1875, and 1950 pixels across (the width of the page and 600 pixels at 300 dots per inch, never the
  natural 12000) under every way of giving the files, each with its own warning `PM0038` at its own line (3, 5, and 7),
  no `PM0025`, and no information diagnostic.
- `PrintMarkLibrary_WideFigures_VeryWideAndVeryTallSvgWithPattern_PixelsWithinTheLimits`
  (`PrintMark-Lib-WideFiguresPixels`): A 46446 by 3870 and a 3870 by 46446 picture with a pattern are two images, none
  more than 8192 pixels on a side or 16 million pixels in all, a wide one and a tall one, with a `PM0038` for each and
  no refusal.
- `PrintMarkLibrary_WideFigures_WideSvg_SameBytesEveryRun` (`PrintMark-Lib-WideFiguresOutput`): The 46446 by 3870
  picture, drawn and as pixels, gives the same bytes when compiled twice and from memory, a trusted scope, and memory
  over a scope.
- `PrintMarkLibrary_WideFigures_WideSvg_StrictFailsOnlyForWarnings` (`PrintMark-Lib-WideFiguresPixels`): In a strict
  project the three figures with a gradient fail the build with exactly three errors, all `PM0038`, the three figures
  drawn as vectors pass with nothing reported, and the lax project of the first succeeds with three warnings.
- `PrintMarkLibrary_WideFigures_PdfAAndPdfUaPass` (`PrintMark-Lib-WideFiguresOutput`): A document with a vector and a
  pixel figure of 46446 by 3870 units is a PDF/A-3a, -3b, and -3u file with no PDF/A or accessibility finding, and one
  image.
- `PrintMarkLibrary_WideFigures_NaturalSizeBeyondTheBound_IsRefusedWithoutUselessAdvice`
  (`PrintMark-Lib-WideFiguresBound`): A picture that declares 30 million units is the one `PM0025` of its line that
  names the file and the bound of 8000000 and does not advise a smaller width, and the document is still written.
- `PrintMarkLibrary_WideFigures_ExtremeShapeWithFilter_EveryFileAccess_IsNeverDropped` (`PrintMark-Lib-ExtremeFigures`):
  The repro of the review (an SVG one unit across and 10000 high with a pattern fill, which the translator refuses), the
  same on its side, and the same at 1 million units are each one image of at most 8192 pixels on each side (one pixel
  across for a tall one, one high for a wide one) with the one warning `PM0038` and no `PM0025`, `PM0024`, or `PM0026`,
  with files from a trusted scope, a scope that confines file access (within and block), memory, memory over a scope,
  and memory alone through the overload that returns the bytes.
- `PrintMarkLibrary_WideFigures_ExtremeShapeWithFilter_StrictFailsOnlyForThePixels` (`PrintMark-Lib-ExtremeFigures`): In
  a strict project the one by 10000 picture fails the build with errors that are all `PM0038` (no `PM0025`), and the
  image is in the file.
- `PrintMarkLibrary_WideFigures_ExtremeShapes_PdfAAndPdfUaPassAndTheBytesAreTheSame` (`PrintMark-Lib-ExtremeFigures`): A
  document with a one by 10000 and a 10000 by one picture is a PDF/A-3a, -3b, and -3u file with no PDF/A or
  accessibility finding and two images, and compiling it twice gives the same bytes.
- `PrintMarkLibrary_WideFigures_ThreeFailingFigures_InTwoFiles_AreThreeDiagnostics`
  (`PrintMark-Lib-DiagnosticsPerPlace`): Three pictures that are not found in two Markdown sources are three `PM0024`
  diagnostics, `docs/a.md` lines 3 and 7 and `docs/b.md` line 3, not one.
- `PrintMarkLibrary_InlineImages_PictureInsideText_IsDrawnOnTheLine` (`PrintMark-Lib-InlineImages`): In a strict
  project, pictures in a sentence, in a list item, and in a quotation are drawn on their lines with no diagnostic: one
  image object (the raster file used three times) and one vector picture, three `Figure` elements with their
  alternative text that are children of their paragraphs, and a sentence that reads on around the picture on one line.
- `PrintMarkLibrary_InlineImages_ReadingOrder_IsTextFigureText` (`PrintMark-Lib-InlineImages`): The content of a
  paragraph with a picture, read from the file, is a text, the figure element, and the text after it, in that order.
- `PrintMarkLibrary_InlineImages_AreAccessibleAndDeterministic` (`PrintMark-Lib-InlineImages`): The document with
  pictures in sentences has no accessibility finding, three figure elements (the picture without alternative text is
  decoration), and the same bytes when compiled twice.
- `PrintMarkLibrary_InlineImages_PictureInTableCell_IsReplacedByItsAlternativeTextAndReported`
  (`PrintMark-Lib-InlineImagesNotPlaced`): A picture in a table cell is replaced by its alternative text, no image is
  embedded, and one warning names the file and the line.
- `PrintMarkLibrary_InlineImagesNotPlaced_AreReportedAndFailStrict` (`PrintMark-Lib-InlineImagesNotPlaced`): A remote
  picture in a sentence and a picture in a table cell each give `PM0002` as a warning and a successful compilation, and
  as an error and a failed compilation in a strict project; in both the alternative texts are printed and no figure
  exists.
- `PrintMarkLibrary_MetadataLineBreaks_SignerRoleBreaksLines` (`PrintMark-Lib-MetadataLineBreaks`): Roles written with
  `<br>`, with an escaped line feed, and as a block scalar are two lines each in a signatories part, in the table and in
  the stacked layout, with the first word above the second and no tag printed, and no accessibility finding.
- `PrintMarkLibrary_PictureProblems_MissingCorruptAndBrokenVector_AreReportedAndReplacedByText`
  (`PrintMark-Lib-PictureProblems`): A picture that is missing, a raster file that is not an image, and a vector file
  that is not valid are three warnings with the file and the lines 3, 5, and 7, each picture is replaced by its
  alternative text, and the text after them is still there.
- `PrintMarkLibrary_PictureProblems_RemotePicture_IsNeverFetchedAndReported` (`PrintMark-Lib-PictureProblems`): A
  picture at an `https` address gives one warning with the file and the line, its alternative text is printed, and no
  image is in the file.
- `PrintMarkLibrary_Diagrams_MermaidFence_IsDrawnAsFigureWithCaption` (`PrintMark-Lib-Diagrams`): A Mermaid fence is a
  figure with its caption and its source is not printed (the compile has no file scope, and the diagram is drawn as
  vector graphics all the same; see the next scenarios).
- `PrintMarkLibrary_Diagrams_FailingDiagram_ShowsItsSourceAndReports` (`PrintMark-Lib-Diagrams`): A Mermaid fence
  whose text is not a diagram gives one warning with the file and the line, its source is printed, and there is no
  figure.
- `PrintMarkLibrary_VectorPictures_DiagramsAndSvgFile_ArePathsAndTextWithAlternativeText`
  (`PrintMark-Lib-VectorPictures`): An SVG file and a Mermaid, a PlantUML, and a Vega-Lite diagram, compiled with a
  trusted file scope, have no image object and no image drawn, paths painted (lines, curves, a dash) and text shown, the
  labels of every picture in the extracted text, four figure elements with the alternative text (the caption for a
  diagram), no accessibility finding, and no `PM0038`.
- `PrintMarkLibrary_VectorPictures_PdfA3StrictProject_ReportsNoFinding` (`PrintMark-Lib-VectorPictures`): The same
  pictures in a project that asks for PDF/A-3u and is strict compile with no `PM0034` and no `PM0011`, no image object,
  the PDF/A claim with conformance U, and no accessibility finding.
- `PrintMarkLibrary_VectorPictures_SameInputTwice_GivesIdenticalBytes` (`PrintMark-Lib-VectorPictures`): The same
  document compiled twice, each time through a file scope of its own (a different folder each time), gives the same
  bytes.
- `PrintMarkLibrary_VectorDiagram_DiagramWithoutFileScope_IsVectorWithNoPM0038` (`PrintMark-Lib-VectorFallback`): A
  Mermaid fence compiled with no file scope is a vector drawing (no image object, its labels as text) with no `PM0038`,
  a figure with its alternative text, and no accessibility finding: the diagram is drawn in memory, whatever the file
  access.
- `PrintMarkLibrary_VectorDiagram_ContainedScope_DiagramsAndSvgFileAreVector` (`PrintMark-Lib-VectorFallback`): Through
  a scope that confines file access (the link modes within and block, two cases of one parameterized scenario), the
  three diagrams and the SVG file are vector drawings: no image object, the labels in the text, and no `PM0038`.
- `PrintMarkLibrary_VectorFallback_SvgWithPattern_WarningAndAStrictProjectFails` (`PrintMark-Lib-VectorFallback`): An
  SVG with a pattern is one image, with one `PM0038` of severity warning that names the pattern and the line, a figure
  with its alternative text, and a successful compile when the project is not strict; the same project with
  `strict: true` has the `PM0038` as an error and the compile is not successful.
- `PrintMarkLibrary_SvgVectors_IssueFile_StrictCleanAndNoImageObject` (`PrintMark-Lib-VectorSvgCoverage`, a theory of
  the three files, in `PrintMarkLibrarySvgVectorTests.cs`): Each of the SVG files of the issue that reported the
  features (letter spacing, the font size `initial`, and `preserveAspectRatio="none"`) compiles in a strict project with
  no diagnostic of severity warning or worse, no `PM0038`, and no image object;
  `PrintMarkLibrary_SvgVectors_AllIssueFiles_TextStaysTextAndNoImageObject` has all three in one document at their
  natural size (the uneven one 225 by 75 points) with their labels as extractable text,
  `PrintMarkLibrary_SvgVectors_Content_HasTheOperatorsOfTheFeature` shows the character spacing operator in the spaced
  figure and none in the other, and, for the uneven one at its natural size (no size or scale), a transform for each of
  its two strokes, `PrintMarkLibrary_SvgVectors_UnevenFileAtItsNaturalSize_StretchedFigureOf225By75Points` compiles the
  exact file of the issue as `![](un.svg)` and finds a figure of 225 by 75 points, the stretch `3 0 0 1 0 0 cm` under
  each of the two strokes, no image object, and no diagnostic of severity warning or worse, and
  `PrintMarkLibrary_SvgVectors_DeclaredSizeEdgeCases_FigureSize` gives the sizes of the same file with the width and
  height in points (225 by 75), with `width=3in` (216 by 72), with `size=100x100` (75 by 75), with a width only, and
  with a percentage (75 by 75, the view box).
- `PrintMarkLibrary_SvgVectors_IssueFiles_SameBytesEveryRun` and
  `PrintMarkLibrary_SvgVectors_IssueFiles_PdfAAndPdfUaPass` (`PrintMark-Lib-VectorSvgCoverage`): the three files give
  the same bytes on every run, and the PDF/A-3a, -3b, and -3u files have no PDF/A and no accessibility finding.
- `PrintMarkLibrary_SvgVectors_NextToAnUnsupportedFigure_OnlyThatFigureIsPixels` (`PrintMark-Lib-VectorSvgCoverage`): A
  figure with a pattern between figures with the new features is the one `PM0038` and the one image object.
- `PrintMarkLibrary_SvgVectors_IssueFilterFile_StrictCleanWithOneImageForTheElementAndOneNote`
  (`PrintMark-Lib-VectorSvgCoverage`): The file of the issue with a drop shadow on a shape compiles in a strict project
  with no warning and no `PM0038`, has one image (one `Do`; two image objects, the image and its soft mask) and one
  information note that names the element; `PrintMarkLibrary_SvgVectors_FilterOnAShape_TextAndPathsAroundItStayVector`
  keeps the label text extractable and the frame a path; `PrintMarkLibrary_SvgVectors_IssueFilterFile_SameBytesEveryRun`
  gives the same bytes; `PrintMarkLibrary_SvgVectors_IssueFilterFile_PdfAAndPdfUaPass` has no PDF/A or accessibility
  finding at the three levels (the soft mask is allowed), and its image and soft mask follow the PDF/A-3 image and
  transparency rules (an 8-bit `DeviceGray` soft mask of the size of the image with no mask of its own, no
  interpolation or alternates, no soft mask in a graphics state, only standard blend modes, and the PDF/A output
  intent), with the label beside the shadow still text; and
  `PrintMarkLibrary_SvgVectors_SeventeenFilteredElements_WholePictureIsPixels` shows that 16 filtered elements are a
  drawing and 17 are pixels as a whole with `PM0038` and the reason.
- `PrintMarkLibrary_FigureTableNumbering_Captions_AreNumberedAndListed` (`PrintMark-Lib-FigureTableNumbering`): Two
  diagrams and a table are numbered per kind in order and appear in the list of figures and the list of tables.
- `PrintMarkLibrary_CodeHighlighting_EachLanguage_ColorsTokensAndKeepsTheCode` (`PrintMark-Lib-CodeHighlighting`,
  `PrintMark-Lib-CodeHighlightingMore`): For each of C#, PowerShell, JSON, YAML, XML, shell, TOML, INI, Markdown,
  Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, and JSON Lines (18 cases of one parameterized
  scenario) the lines of a listing are the lines of the code, the text of the page is the same as for the same code in a
  fence without a language, and the highlighted listing sets at least two more fill colors than the plain one.
- `PrintMarkLibrary_CodeHighlighting_ShellAndTomlFences_SameDocument_CompileCleanAndAccessible`
  (`PrintMark-Lib-CodeHighlightingMore`): A bash fence and a TOML fence in one document compile with no diagnostic,
  their code is on the page, and the file has no accessibility issue.
- `PrintMarkLibrary_CodeHighlighting_FenceOptions_ReachThePdfWithoutChangingTheCode` (`PrintMark-Lib-CodeHighlighting`,
  `PrintMark-Lib-CodeFenceOptions`): A C# fence with line numbers, a first line, and a caption prints the caption, the
  numbers from the first line, the unchanged code, and at least four different colors.
- `PrintMarkLibrary_CodeFenceOptions_FontSizeWrappingAndHighlightedLines_ReachThePdf`
  (`PrintMark-Lib-CodeFenceOptions`): A font size of 7 sets the code in that size, a highlighted line adds a filled box
  behind it, a line a little wider than the page wraps by default and stays in one row, in a smaller size, when wrapping
  is switched off.
- `PrintMarkLibrary_Admonitions_NoteAndWarning_AreBoxedWithTitles` (`PrintMark-Lib-Admonitions`): A note and a warning
  show their titles and texts on filled boxes, and the file stays accessible.
- `PrintMarkLibrary_Admonitions_CustomStyle_IsBoxedWithThemeTitleAndTagged` (`PrintMark-Lib-Admonitions`): A block of
  the style `verdict`, which a theme defines with a title and colors, shows the title of the theme and its text on a
  filled box, its content is one division of the tagged structure (as is the content of a note next to it), and the file
  stays accessible.
- `PrintMarkLibrary_TableOfContents_TocPart_ListsHeadingsWithPageNumbersAsLinks` (`PrintMark-Lib-TableOfContents`): A
  contents part lists three headings with a link each, and the number printed for the last one is the page of its
  heading.
- `PrintMarkLibrary_TableOfContents_ThemeDepthAndLeader_ConfigureTheAppearance` (`PrintMark-Lib-TableOfContents`): With
  the built-in theme the contents list a two-level heading outline with dot leaders; with a theme of depth 1 and the
  leader `-` they list only the chapters with dash leaders.
- `PrintMarkLibrary_Bookmarks_Headings_AreOutlineWithNamedDestinations` (`PrintMark-Lib-Bookmarks`): The outline lists
  both headings at their levels and pages, and a link of the document goes to the destination of the second heading.
- `PrintMarkLibrary_Bookmarks_CaptionDestinations_AreReachedFromTheLists` (`PrintMark-Lib-Bookmarks`): The list of
  figures and the list of tables each hold one link, to a resolved named destination whose page shows the caption
  "Figure 1: The flow" and "Table 1: The sizes".
- `PrintMarkLibrary_CrossFileLinks_FileAnchor_IsInternalLinkAndStrictModeReportsMissingTargets`
  (`PrintMark-Lib-CrossFileLinks`): A link to a heading of another file is an internal link, a link to a file outside
  the document is an external link on the base address, and a link to a missing heading is a warning that strict mode
  makes an error.
- `PrintMarkLibrary_StrictImages_MissingFigureImage_WarnsAndWritesTheDocumentOrFailsWhenStrict`
  (`PrintMark-Lib-StrictImages`): A file with a figure whose image does not exist is compiled as a default project and
  as a strict project; the finding `PM0024` is a warning with a successful result by default and an error with an
  unsuccessful result when strict, at the source and the line of the figure, and the line `[Image: Architecture]` is in
  the document in both.
- `PrintMarkLibrary_Signatories_Part_ListsGroupsSignersAndLines`,
  `PrintMarkLibrary_Signatories_ManySigners_RollOverWithRepeatedHeadings`, and
  `PrintMarkLibrary_SignatureFields_Enabled_AreOnTheSignatureLinesAndTagged` (`PrintMark-Lib-Signatories`): The first
  lists the groups, the signers, and the lines to sign and date from the metadata; the second lets many signers roll
  over to further pages with the group headings repeated; the third writes one empty signature field per signer on its
  signature line, tagged as a form element, with the accessibility checker reporting nothing.
- `PageLayerPainter_SignatoriesLayer_CoverBox220_FiveSigners_AllAppearInOrderAcrossCoverAndContinuationPage` and
  `PageLayerPainter_SignatoriesLayer_SignerTallerThanAPage_IsPlacedAndReportedAndFailsStrict`
  (`PrintMark-Lib-SignatoryRollover`, in `Layout/SignatoriesLayerTests.cs`, which compile whole projects like the system
  tests): a cover with an approvals box of 220 points shows the one author and four approvers once and in order over the
  cover and a continuation page under "Approvals (continued)" with the pages numbered 1 to 3 and nothing reported, and a
  signer whose text is taller than a page is still placed and reported as `PM0022`, a warning that becomes an error in a
  strict project.
- `PrintMarkLibrary_Revisions_Part_PrintsTheTableAndTheHeading` and
  `PrintMarkLibrary_Revisions_ManyAndNone_RepeatHeaderAndShowEmptyText` (`PrintMark-Lib-RevisionHistory`): The first
  prints the heading and the table of the revisions of the metadata; the second repeats the table header on every page
  for many revisions and shows the text of the theme when there are none. These scenarios, and the signatory ones, are
  in `SignatoryTests.cs` and `SignatureFieldTests.cs` and carry the system prefix.
- `PrintMarkLibrary_Revisions_ShowEmptyFalse_IssueReproduction_OneNotTwoPages` (`PrintMark-Lib-RevisionHistory`): The
  exact project of issue 58 (a revisions part and a body, no `revisions` metadata) has two pages without the key (the
  page of "No revisions recorded." and the body, footers "Page 2 of 2") and one page with `show-empty: false` (footer
  "Page 1 of 1", no heading or empty text, one outline item), with no diagnostic in either.
- `PrintMarkLibrary_Revisions_ShowEmptyFalse_Omitted_LeavesNoContentsEntryAndMovesPageNumbers`
  (`PrintMark-Lib-RevisionHistory`): With a contents part before it, the omitted part has no contents entry and the
  body is listed on page 2; with one revision the contents list "Revision History" on page 2 and the body on page 3.
- `PrintMarkLibrary_Revisions_ShowEmptyFalse_Output_IsDeterministicAndPdfAAndPdfUaValid`
  (`PrintMark-Lib-RevisionHistory`): For every PDF/A-3 level, the document with the omitted part is identical for two
  compilations, has no PDF/A or accessibility finding, and passes the accessibility check of the file.
- `PrintMarkLibrary_Revisions_ShowEmptyFalse_MetaOverrideCreatesTheFirstRevision_KeepsThePart`
  (`PrintMark-Lib-RevisionHistory`): A revision that the host creates with `Meta` (`revisions.0.*`) keeps the part of a
  `show-empty: false` project; without the override the part is omitted.
- `PrintMarkLibrary_Attachments_Sources_AreEmbeddedAsAssociatedFiles` (`PrintMark-Lib-Attachments`): The two sources
  `docs/a.md` and `docs/b.md` are embedded as `a.md` and `b.md` (relative to their common folder, never to the working
  folder), as UTF-8 text without a byte-order mark, with the media type of Markdown, the relationship Source, the
  given date, and a valid checksum.
- `PrintMarkLibrary_Attachments_Project_EmbedsSourcesProjectFilesAndExtraFiles` (`PrintMark-Lib-Attachments`): A project
  that asks for its sources, its project and theme files, and two extra files (one with its own name, description, media
  type, and relationship) embeds exactly those five files with those properties; the options that switch the settings
  off win over the project, and a project without the settings embeds nothing.
- `PrintMarkLibrary_Attachments_MissingFileAndDuplicateName_AreReported` (`PrintMark-Lib-Attachments`): A listed file
  that does not exist and two attachments with the same name are errors when the project is loaded.
- `PrintMarkLibrary_PdfA_EachLevel_IdentifiesTheFileAndPassesTheCheckers` (`PrintMark-Lib-PdfA`): For each of the levels
  a3a, a3b, and a3u (three cases of one parameterized scenario) the file carries the PDF/A part 3 and its conformance
  letter next to the PDF/UA identification, the PDF/A checker and the accessibility checker find nothing, and the given
  creation and modification dates are kept.
- `PrintMarkLibrary_PdfA_Default_LeavesTheOutputAsItWas` (`PrintMark-Lib-PdfA`): Without a level the file has no PDF/A
  identification and no attachment, and its bytes are those of a compilation with the settings switched off.
- `PrintMarkLibrary_PdfA_ConformingDocument_ReportsNoFindingEvenWhenStrict` (`PrintMark-Lib-PdfA`): A strict project
  with PDF/A level a3u compiles successfully and reports no finding of the PDF/A check. A finding itself (a warning, or
  an error in strict mode) cannot be provoked through the public API of a conforming library, so that behavior is
  verified by the unit scenario `PrintMarkCompiler_CheckPdfA_Findings_AreWarningsOrErrorsWhenStrict` of the requirement
  `PrintMark-Compiler-PdfACheck`.
- `PrintMarkLibrary_PdfA_WithSignatureFields_IsAnErrorAndWritesNoClaim` (`PrintMark-Lib-PdfASignatureFields`): A project
  with `pdfa: a3u` and a signatories part with signature fields does not compile successfully, reports `PM0032` as an
  error that names the rule, and the file carries no PDF/A identification.
- `PrintMarkLibrary_CustomFonts_TrueTypeFont_IsLoadedUsedAndBadFontIsReported` (`PrintMark-Lib-CustomFonts`): A font
  file next to a theme file is used by a style and embedded; a file that is not a font is an error that names it.
- `PrintMarkLibrary_CustomFonts_CffFont_IsSubsetWithoutDiagnostic` (`PrintMark-Lib-CustomFonts`): An OpenType font with
  CFF outlines is used and embedded as a subset (a subset tag, and a font program smaller than half of the font file)
  without a diagnostic.
- `PrintMarkLibrary_CustomFonts_FontOutsideTheScope_IsRefused` (`PrintMark-Lib-CustomFonts`): A font file outside the
  allowed roots of the file scope is an error of the project.
- `PrintMarkLibrary_Help_Catalog_TeachesProjectsMarkdownAndDiagnostics` (`PrintMark-Lib-HelpCards`,
  `PrintMark-Lib-HelpTopics`): The catalog of the help cards of the library, read through its public API, has the cards
  for projects, tables, the diagnostic codes, and fields, each with the facts that matter, and its roots are the list
  that the library publishes.
- `PrintMarkLibrary_Help_Cards_StateTheCodeValues` (`PrintMark-Lib-HelpTopics`): The cards state the version line of a
  project, the PDF/A level a3u, the last diagnostic code, and the limits of the YAML reader exactly as the code has
  them.
- `PrintMarkLibrary_Help_Cards_PassValidationWithTheClosedTagVocabulary` (`PrintMark-Lib-HelpValidation`): The
  composition that a host creates from the cards passes the validation of HelpCards with warnings treated as errors,
  every card has a scope tag, and no card has a tag outside the closed vocabulary.
- `PrintMarkLibrary_Help_HostCatalog_ComposesLibraryAndHostCards` (`PrintMark-Lib-HelpHosting`): A host that imports the
  source of the library composes its own card, which links to a library card, with the library cards; a view by tags
  leaves out the cards about hosting and the card of the host.
- `PrintMarkLibrary_HelpCards_HostingOperations_MergeListFindSearchRenderAndFilter` (`PrintMark-Lib-ApiReference`): The
  hosting operations that the API reference describes for the help cards run as described, through the public API of the
  package alone: the host merges the library source into its own catalog (`PrintMarkHelp.Source` imported by a host
  source, and `PrintMarkHelp.Configure`), lists the roots in the published order (the roots of the library first, then
  the root of the host), finds a card by id (and gets null for an unknown id), searches by words within a maximum,
  renders a card as text, Markdown, and valid JSON, filters by tag, and links to a card of the library by the local id
  and by the qualified id of the library source. The unit scenario of the `PrintMarkHelp` unit that runs the same
  operations (`PrintMarkHelp_Catalog_ListSearchAndRender_WorkAsDocumented`) is cited by the requirement of that unit.
- `PrintMarkCompiler_ApiExamples_XmlDocAndLibraryDescription_Compile` (`PrintMark-Lib-ApiReference`): Every C# example
  of the XML documentation (both namespace documentation classes included) and of the library description of the API
  reference compiles against the public API with no namespace imported but the ones that the example names.
- `PrintMarkLibrary_Help_Examples_CompileThroughThePublicCompiler` (`PrintMark-Lib-HelpExamples`): The files of the
  example of the project card are saved to a scratch folder, loaded strictly through the public loader, and compiled
  through the public compiler; nothing above information is reported and the PDF file has at least three pages.
- `PrintMarkLibrary_Help_Examples_EveryCardCompilesStrictlyThroughThePublicCompiler` (`PrintMark-Lib-HelpExamples`): The
  files of every card that shows files are saved to a scratch folder, loaded strictly through the public loader (as a
  project file, a Pandoc defaults file, or Markdown files), and compiled through the public compiler; no card reports
  anything above information and every compilation makes at least one page.
- `PrintMarkLibrary_Help_ThemeCards_ExampleThemesCompileAndNameEveryRootSection` (`PrintMark-Lib-HelpThemeSections`):
  The cards of the theme tree (the card `theme` and its children) and the cards `signatures`, `revisions`, and
  `navigation` are read through the catalog; the card `theme` names every section of a theme file (`extends`, `name`,
  `palette`, `fonts`, `constants`, `typography`, `heading-numbers`, `navigation`, `signatories`, `revisions`, `styles`,
  `defaults`, and `page-templates`), every one of them is a key at the root of an example theme of one of those cards,
  and the files of every card of the tree that shows files are loaded strictly and compiled through the public compiler
  with nothing above information. This is all that the system requirement claims. The key table is internal, so the
  proof that every key at every level is shown and explained, that the example themes load without a problem, and that
  the cards state true ranges and defaults is made by the unit scenarios of the `PrintMarkHelp` unit, which the
  requirements `PrintMark-PrintMarkHelp-ThemeKeyCoverage`, `PrintMark-PrintMarkHelp-ThemeKeyExplanation`,
  `PrintMark-PrintMarkHelp-ThemeExamples`, and `PrintMark-PrintMarkHelp-ThemeKeyFacts` cite.
- `PrintMarkLibrary_Help_Codes_ReportedDiagnosticsAreDocumented` (`PrintMark-Lib-HelpCodes`): A project with an unknown
  key and a document with raw HTML, an unknown span class, and a link to a missing heading is loaded and compiled
  through the public API; every diagnostic code that is reported is named in the card `errors/codes`. The diagnostic
  codes themselves are internal, so the comparison of the complete set of codes with the card, in both directions, is
  verified by the unit scenarios of the `PrintMarkHelp` unit, which the requirement `PrintMark-PrintMarkHelp-ErrorCodes`
  cites.

### Markdown Extensions: Definition Lists, Scripts, Task Lists, and Captions

These scenarios are in `PrintMarkLibraryMarkdownParityTests.cs`; they use the public API only and read the file back.

- `PrintMarkLibrary_DefinitionList_TermsAndDefinitions_AreExtractedInOrder` and
  `PrintMarkLibrary_DefinitionList_Structure_IsListWithLabelsAndBodies` (`PrintMark-Lib-DefinitionLists`): a glossary is
  compiled with no warning, the terms and the definitions are extracted in reading order, the terms are bold and the
  definitions are indented, and the structure is one list with an item for each definition, the terms in the labels and
  the definitions in the bodies, with no accessibility finding.
- `PrintMarkLibrary_TableCaption_ColonSyntax_StillCaptionsTheTable` (`PrintMark-Lib-DefinitionLists`): the colon caption
  of a pipe table (below it, above it after a paragraph, above it after a heading) and of a grid table, and the `Table:`
  caption, still number and print the table ("Table 1: Timing") with the definition lists on, without the label text,
  with no list in the structure and no accessibility finding.
- `PrintMarkLibrary_TaskList_Boxes_AreDrawnFromFallbackFontsAndLabeled`,
  `PrintMarkLibrary_Scripts_SuperscriptAndSubscript_AreSmallerAndShifted`, and
  `PrintMarkLibrary_Scripts_DoubleTildeStrikes_SingleTildeLowers` (`PrintMark-Lib-ScriptsAndTaskLists`): both boxes and
  the bullet of an ordinary item are extracted (as the labels of the items) with no replacement character and no
  missing-glyph report; a superscript and a subscript are smaller glyphs above and below the baseline and the text reads
  as typed; two tildes draw one more line through the text and one tilde draws none and lowers its text.
- `PrintMarkLibrary_MarkdownExtensions_CompileTwice_ByteIdentical`, and
  `PrintMarkLibrary_MarkdownExtensions_PdfA3_IsIdentifiedAndAccessible` (`PrintMark-Lib-DefinitionLists` and
  `PrintMark-Lib-ScriptsAndTaskLists`): a document with all three is byte for byte the same when compiled twice, and
  compiled at PDF/A-3a and 3u it is identified with its level, reports no PDF/A and no accessibility finding, and
  passes the accessibility checker.
- `PrintMarkLibrary_MarkdownExtensions_ThemeKeys_AreHonoredInThePdf` (`PrintMark-Lib-DefinitionLists` and
  `PrintMark-Lib-ScriptsAndTaskLists`): a strict project whose theme sets the done box, the indent of the definitions,
  and the script scale compiles with no warning and the file shows the box, the indent, and the smaller script.

### Footnotes

These scenarios are in `PrintMarkLibraryMarkdownParityTests.cs` (and one in `Navigation/SampleProjectTests.cs`); they
use the public API only and read the file back.

- `PrintMarkLibrary_Footnotes_NotesAreAtTheBottomOfThePageInReadingOrder` (`PrintMark-Lib-Footnotes`): a document with a
  note of two paragraphs, an inline note, and notes in a table cell, a list item, and an admonition compiles with no
  warning to one page; the numbers are small lines after the sentences, the six lines of notes are in the order of their
  references, below the last line of the body and above the footer, smaller than the body text, and no definition text
  is left in the body.
- `PrintMarkLibrary_Footnotes_Structure_HasNotesLabelsAndReferences` (`PrintMark-Lib-Footnotes`): the structure has five
  `Note` elements, each with an `Lbl` that holds a `Link` and then its paragraphs (two for the first), five `Reference`
  elements numbered 1 to 5 with a `Link` inside (also in a table cell), the notes after the body, and no accessibility
  finding.
- `PrintMarkLibrary_Footnotes_LinksGoBothWays` (`PrintMark-Lib-Footnotes`): the page has ten internal links, five to the
  notes and five back to the references, every destination exists on the page, and every note is linked in both
  directions.
- `PrintMarkLibrary_Footnotes_PagesHoldTheNotesOfTheirLines` (`PrintMark-Lib-Footnotes`): in a document of several pages
  a short note stands on the page of its reference and nowhere else, a note of 400 words that does not fit a page has
  every word once and in order over the pages that hold it, and the structure passes the accessibility checker.
- `PrintMarkLibrary_Footnotes_CompileTwice_ByteIdentical` and
  `PrintMarkLibrary_Footnotes_PdfA3_IsIdentifiedAndAccessible` (`PrintMark-Lib-Footnotes`): the document is byte for
  byte the same when compiled twice, and compiled at PDF/A-3a, 3u, and 3b it is identified with its level, reports no
  PDF/A and no accessibility finding, and passes the accessibility checker.
- `PrintMarkLibrary_Footnotes_NoteElements_HaveUniqueIdentifiers` (`PrintMark-Lib-Footnotes`): a document with three
  notes, the last too long for a page, writes an identifier for every `Note` element of the structure and no identifier
  twice.
- `PrintMarkLibrary_Footnotes_ThemeKeys_AreHonoredInThePdf` (`PrintMark-Lib-Footnotes`): a strict project with two parts
  and a theme that numbers by part, writes the label as `n.`, and sets the size and indent of the notes compiles with no
  warning, and each part has its note numbered 1, in the size and at the indent of the theme.
- `NavigationSubsystem_SampleProject_TechnicalBuildNotes_FootnotesStandOnThePageOfTheirReference`
  (`PrintMark-Lib-Footnotes`): the three notes of the build notes sample (one of two paragraphs under the fault codes
  table, one in the units, and an inline note) stand on the page of their references, the structure has three notes and
  no finding, and each note has its two links.

### Long tokens

The tests are in `PrintMarkLibraryLongTokenTests.cs`.

- `PrintMarkLibrary_LongTokens_TraceMatrix_FitsWithoutWarningAndExtractsUnbroken` (`PrintMark-Lib-LongTokens`): a trace
  matrix of two long requirement ids and test names that gave `PM0027` before compiles with no warning, no line goes
  past the right margin, no name stands whole on a line and the names begin with `PrintMarkLibrary_` on their first
  line, no piece has a hyphen, the extracted text has every name whole in reading order, and the accessibility checker
  has no finding.
- `PrintMarkLibrary_LongTokens_TableCell_BreaksAfterUnderscoresAndAtCamelCase` (`PrintMark-Lib-LongTokens`): in every
  column, a piece of a broken name ends at an underscore or hyphen or the next piece starts with a capital (at least six
  breaks are checked), and a name that fits its column stays on one line.
- `PrintMarkLibrary_LongTokens_InlineCode_BreaksInsideTheMarginsAndExtractsUnbroken` (`PrintMark-Lib-LongTokens`): a
  paragraph with two long file paths in inline code has no line past the margin and extracts as written.
- `PrintMarkLibrary_LongTokens_WiderThanALine_BreaksAnywhereAsLastResort` (`PrintMark-Lib-LongTokens`): a token of 140
  capitals without a natural point breaks over more than two lines inside the margins and extracts whole.
- `PrintMarkLibrary_LongTokens_TruncatedByColumns_StillReportsWhenNothingCanFit` (`PrintMark-Lib-LongTokens`): ten
  columns of a word of 30 capitals are reported as `PM0027`, and the message names the natural points.
- `PrintMarkLibrary_LongTokens_ThemeSwitches_ControlTableCellsInlineCodeAndText` (`PrintMark-Lib-LongTokens`): with
  `break-tokens: false` on the table style the matrix is reported again; the default is not reported; ordinary text
  breaks at a camelCase boundary with the typography switch on and extracts whole.
- `PrintMarkLibrary_LongTokens_Output_IsDeterministicAndPdfACompliant` (`PrintMark-Lib-LongTokens`): the matrix compiled
  at PDF/A-3a and 3b is byte for byte the same when compiled twice, has no PDF/A and no accessibility finding, and
  passes the PDF/A and accessibility checkers.
- `PrintMarkLibrary_LongTokens_IssueReproduction_RequirementIdsStayWhole` (`PrintMark-Lib-LongTokens`, issue 59): the
  exact document of the issue (a heading and a pipe table whose delimiter row has 3, 3, and 66 dashes, with `REQ-001`
  and `REQ-002`, `pump_driver`, and a long sentence per row) is compiled under the default theme, `break-tokens` on and
  off on the table style, and on and off on the typography: no diagnostic, no line past the margin, the line of each row
  starts with its ID followed by `pump_driver` (the ID is not cut at the hyphen: no line starts with `REQ- ` or with the
  digits), both rows are complete in the extracted text, and the accessibility checker has no finding.
- `PrintMarkLibrary_LongTokens_ShortIdsAndLongNamesInOneTable_IdsWholeNamesBroken` (`PrintMark-Lib-LongTokens`): a table
  with the ID `REQ-001` in one row and an ID of exactly 20 characters in another, in front of two test names that cannot
  fit their columns whole, has no diagnostic, both IDs at the start of their lines, the long names broken (none whole on
  a line, the first piece begins with `PrintMarkLibrary_`), no line past the margin, and the ID and the names in reading
  order in the extracted text.
- `PrintMarkLibrary_LongTokens_IssueDocument_IsDeterministicAndPdfAAndPdfUaValid` (`PrintMark-Lib-LongTokens`): the
  document of the issue compiled at PDF/A-3a and 3b is byte for byte the same when compiled twice, has no PDF/A and no
  accessibility finding, passes the PDF/A and PDF/UA checkers, and has the whole ID at the start of its row.

The break ladder tests (`PrintMark-Lib-BreakLadder`, and `PrintMark-Lib-LongTokens`) are in the same file:

- `PrintMarkLibrary_Ladder_RoomForEverything_IdsAndNamesWhole`: a table with room has no diagnostic and each row on one
  line (`REQ-001 Short_Name`).
- `PrintMarkLibrary_Ladder_LongTestName_BreaksAtNaturalPointsNeverBeforeADigit`: four columns of a test name with `-001`
  in it have no `PM0027`, no line past the margin, no name whole on a line, no piece that ends at a hyphen, `Ladder-001`
  on a line, and the names whole in the extracted text.
- `PrintMarkLibrary_Ladder_CrowdedTable_ShortIdsBreakAtTheirHyphenBeforeAnyCharacterBreak`: six columns of the ID
  `SYS-REQ-0001234` have no `PM0027`, only pieces that end at a hyphen or are the digits, the whole IDs in the extracted
  text, and no accessibility finding.
- `PrintMarkLibrary_Ladder_ShortIdsWithAnySeparator_WholeWithRoomAndBrokenAtSeparatorsWhenCrowded`: a table with room
  has `SYS_REQ-001`, `pump.driver`, `src/main`, `key:value`, and `camelCaseId` whole on one line each and no
  diagnostic; eight columns of `SYS_REQ-001` have no `PM0027`, no line past the margin, only pieces `SYS_`, `REQ-`,
  `SYS_REQ-`, or `001` (never the whole ID), the whole IDs in the extracted text, and no accessibility finding.
- `PrintMarkLibrary_Ladder_TwoHundredCharacterHash_CharacterBreaksWithPm0027`: a table with `REQ-001`, a hash of 200
  characters, and a sentence has exactly one `PM0027` warning that names breaking between characters, no line past the
  margin, the ID at the start of its row, the row whole in the extracted text, and no accessibility finding.
- `PrintMarkLibrary_Ladder_BreakTokensFalse_SkipsNaturalAndHyphenRungs`: with `break-tokens: false` the crowded table is
  reported once, no line goes past the margin, and every character is drawn.
- `PrintMarkLibrary_Ladder_BreakTokensFalse_KeepsTheStandardWrapAfterAHyphenNeverBeforeADigit`: with `break-tokens:
  false` a long hyphenated word of a crowded table still wraps after its hyphens (the standard Unicode UAX #14 wrap),
  never between `delta-` and `2024`, no line goes past the margin, and the word is on no line whole.
- `PrintMarkLibrary_Ladder_BreakTokensFalse_HyphenWrappedTokenExtractsWholeInATableCell` and
  `PrintMarkLibrary_Ladder_BreakTokensFalse_HyphenWrappedTokenExtractsWholeInProse`
  (`PrintMark-Lib-BreakLadder`): with `break-tokens: false` the eight columns of a crowded table that each hold
  `alpha-bravo-charlie-delta-echo` (and the token with a hyphen before `2024`), and a paragraph that holds a long
  hyphenated token, in the default theme and with `typography: {break-tokens: false}`, wrap after hyphens (no line holds
  the whole token) and the extracted text is the original token with every real hyphen and no space added at a break,
  and no accessibility finding.
- `PrintMarkLibrary_Ladder_DashWrappedTokenExtractsWholeInATableCell` and
  `PrintMarkLibrary_Ladder_DashWrappedTokenExtractsWholeInProse` (`PrintMark-Lib-BreakLadder`): with an en dash and with
  an em dash, and with `break-tokens` false and true, the eight columns of a crowded table that each hold a token of
  dash joined words, and a paragraph that holds a long token of dash joined words, wrap at a dash (no line holds the
  whole token) and the extracted text is the original token, with no space added at a break.: forty columns have one
  `PM0027` warning with the floor message and the advice for a landscape part, no accessibility finding, every letter
  smaller than 9.5 points and inside the margins, no two letters of a line overlapping, and every header and word whole
  in the extracted text.
- `PrintMarkLibrary_Ladder_Output_IsDeterministicAndPdfAAndPdfUaValid`: the crowded table, the hash table, and the forty
  columns at PDF/A-3a and 3b are byte for byte the same when compiled twice, have no PDF/A and no accessibility finding,
  and pass the PDF/A and PDF/UA checkers.

The break hint tests (`PrintMark-Lib-BreakHints`) are in `PrintMarkLibraryHintTests.cs`. Each uses a token of eight
pieces that is wider than a line and reads the PDF file back:

- `PrintMarkLibrary_BreakHints_Paragraph_BreakAtTheHintsAndExtractWhole`,
  `PrintMarkLibrary_BreakHints_TableCell_BreakAtTheHintsAndExtractWhole`, and
  `PrintMarkLibrary_BreakHints_InlineCode_BreakAtTheHintsAndExtractWhole`: for `<wbr>`, the zero-width space, and
  `&shy;` in a paragraph, a pipe-table cell, and inline code (the element `<code>` with the tag, and typed characters in
  a backtick span) the token is drawn over several lines that each end at a whole piece, nothing is reported (no
  `PM0004` for `<wbr>`), nothing is past the margin, the extracted text has the token whole with no hint character and
  no hyphen, and a hyphen is drawn at the end of the broken lines for the soft hyphen only.
- `PrintMarkLibrary_BreakHints_BacktickCodeSpan_KeepsTheMarkupLiteral`: `a<wbr>b` and `c&shy;d` in backticks are drawn
  and extracted as typed.
- `PrintMarkLibrary_BreakHints_CrowdedTable_ColumnsNeedOnlyTheWidestPiece`: four columns whose tokens are far wider than
  the page but whose pieces fit have no report, every cell breaks at its hints and nowhere else (the pieces have
  camelCase points, which come later), and the hyphens are drawn for the soft hyphen only.
- `PrintMarkLibrary_BreakHints_TableCell_HintComesBeforeNaturalPoints`: pieces that are full of underscores break at the
  hint, never at an underscore, as long as a piece fits.
- `PrintMarkLibrary_BreakHints_Heading_TitleAndAnchorHaveNoHints`: the document title taken from a heading with a hint
  and a soft hyphen has neither character, and the heading is drawn and extracted without them.
- `PrintMarkLibrary_BreakHints_Names_TitleOutlineContentsCaptionsAndAltTextHaveNoHints`: in a project with a contents
  part and lists of figures and tables, headings, a table caption, a figure caption, and an inline picture with hints
  and soft hyphens give the title of the document (from the first heading), the outline entries, the entries of the
  contents and of the two lists, the captions, and the alternative texts without a hint character or a drawn hyphen
  (`HeadingName`, the long word whole, `Figure 1: CaptionFigure`, `Table 1: CaptionTable`, the alternative texts
  `CaptionFigure` and `InlineAlt`), the entries are links whose descriptions hold no hint and no hyphen, and the checker
  has no finding. The entry of the long heading in the contents is drawn from the plain text, so it may break between
  characters; the test only requires every letter in order.
- `PrintMarkLibrary_BreakHints_LinkText_DescriptionIsTheOriginalTextWithoutAHyphen`: for `<wbr>`, the zero-width space,
  and `&shy;` a link whose text is the long token is drawn over several lines (with a hyphen only for the soft hyphen)
  and the description of every area is the whole original word, never a piece or a hyphen; a short link with hints is
  described by its text without them.
- `PrintMarkLibrary_BreakHints_Output_IsDeterministicAndPdfAAndPdfUaValid`: a document with every kind of hint in a
  paragraph, a table, a heading, and inline code at PDF/A-3a and 3b is byte for byte the same when compiled twice, has
  no PDF/A and no accessibility finding, and passes the PDF/A and PDF/UA checkers.

The text extraction of the PDF library applies the replacement text (`/ActualText`) of a span once for the whole span,
which is what these tests rely on; a break at a hyphen that is not inside a table cell or inline code (ordinary text
with the switch off) is extracted as before, with a space after the hyphen.

#### Lettered appendices

The system tests of lettered appendices are in `PrintMarkLibraryAppendixTests.cs` and use only the public API and the
readback of the PDF file (`PrintMark-Lib-Appendices`, `-AppendicesContents`, `-AppendicesLinks`, `-AppendicesCounters`,
`-AppendicesIgnored`, and `-AppendicesOutput`):

- `PrintMarkLibrary_Appendices_PartKey_LettersHeadingsContentsAndBookmarks`: a project with a body part and a part with
  `appendix: true` prints "1 Purpose" and "1.1 Scope" in the body and "Appendix A Pinned toolchain", "A.1 Compiler",
  "A.1.1 Archive", "Appendix B Calibration limits", and "B.1 Channel" in the appendices; the contents page lists
  them with the letters; the outline has the same seven titles in order; the heading elements of the structure carry the
  lettered text; and there is no report and no accessibility finding.
- `PrintMarkLibrary_Appendices_Links_StillReachTheHeadingByItsTitle` and
  `PrintMarkLibrary_Appendices_TableNumbers_GoOnAcrossTheBodyAndTheAppendix`: a link written to the title of an appendix
  is written into the file with no report, and the first table of the appendix is "Table 2" in the text and the list of
  tables (never "Table A").
- `PrintMarkLibrary_Appendices_HeadingClass_StartsTheAppendicesInTheFile` and
  `PrintMarkLibrary_Appendices_ThemeKeys_AreHonoredInTextContentsAndOutline`: in a compile of one file the class
  `{.appendix}` (also with an identifier next to it) starts the lettered appendices, the mark is not in the text, the
  outline has the lettered titles, a link to the title has a link annotation, and a theme with `prefix: 'Annex '`, small
  letters, and `format: "{1}-{2}-{3}"` gives "Annex a Limits" and "a-1 Channel" in the text and the outline.
- `PrintMarkLibrary_Appendices_NumbersOff_ReportsWarningAndPrintsPlainHeadings`: in a strict project with heading
  numbers off, an appendix part gives one `PM0042` warning, the project still succeeds, and the headings have no number.
- `PrintMarkLibrary_Appendices_Output_IsDeterministicAndPdfACompliant`: the file with appendices compiled twice at
  PDF/A-3a and 3b is byte for byte the same, has no PDF/A and no accessibility finding, and passes both checkers.

#### Numbered cross-references

The scenarios are in `PrintMarkLibraryCrossReferenceTests.cs` (the library, through a strict project of a body, an
appendix, a contents page, and the lists of figures and tables) and `CrossReferenceIntegrationTests.cs` (the tool):

- `PrintMarkLibrary_CrossReferences_Text_NumbersAgreeWithCaptionsAndHeadings` (`PrintMark-Lib-CrossReferences`): the
  project has no report beyond information; the text has "Figure 1, Table 1, Listing 1 and Section 1.1", "Figures 1, 2",
  "1", "Panel 2", "Table 2 and Appendix A" (both later in the document), "Section A.1", and the captions and headings
  print the same numbers; there is no "??", and an e-mail address, a lone `@`, and `@smith2020` are as typed.
- `PrintMarkLibrary_CrossReferences_ListsOfFiguresAndTables_ShowTheSameNumbers` (`PrintMark-Lib-CrossReferences`): the
  lists of figures and tables print "Figure 1", "Figure 2", and "Table 2" with the captions that the references name.
- `PrintMarkLibrary_CrossReferences_Links_GoToTheTargetsOnTheirPages` (`PrintMark-Lib-CrossReferences`): the links of
  the paragraph go to `pm:figure-1`, `pm:table-1`, `pm:listing-1`, `pm:figure-2`, `pm:table-2`, the section, and the
  appendix, all resolved, on the page of the target (the table and the appendix on later pages).
- `PrintMarkLibrary_CrossReferences_PageForm_NamesThePageOfTheTarget` (`PrintMark-Lib-CrossReferences`): "Figure 1 on
  page n" and "Appendix A on page m" with the pages that the file shows for the targets.
- `PrintMarkLibrary_CrossReferences_Structure_HasReferencesWithLinks` (`PrintMark-Lib-CrossReferences`): the structure
  has the `Reference` elements of the references, with `Link` elements that hold "Figure 1" and "Table 2", and the
  accessibility check has no finding.
- `PrintMarkLibrary_CrossReferences_Unknown_IsAWarningAndAnErrorInAStrictProject` and
  `PrintMarkLibrary_CrossReferences_Unknown_WithoutStrict_IsAWarningAndTheFileIsWritten`
  (`PrintMark-Lib-CrossReferencesReported`): in a strict project an
  unknown figure is `PM0039` and a label used twice `PM0040`, both errors with the file and line and the label in the
  message; without a strict project the same is a warning and the file has "Figure ??", and a reference to a heading
  without a number is `PM0041` and writes the title.
- `PrintMarkLibrary_CrossReferences_ThemeKeys_AreHonoredInThePdf` (`PrintMark-Lib-CrossReferences`): a theme that sets
  every key (short words, `/`, no ranges, a page template, no links) compiles in a strict project without a warning, the
  text has the words, the delimiter, and the template, and the paragraph has no link.
- `PrintMarkLibrary_CrossReferences_Output_IsDeterministicAndPdfACompliant` (`PrintMark-Lib-CrossReferencesOutput`): the
  file compiled twice at PDF/A-3a, 3b, and 3u is byte for byte the same, has no PDF/A and no accessibility finding, and
  has the conformance of the level.
- `PrintMarkTool_CrossReferences_Strict_CompilesAndWritesTheNumbers` and
  `PrintMarkTool_CrossReferences_UnknownLabel_IsAWarningAndAnErrorWithStrict` (`PrintMark-Lib-CrossReferencesReported`):
  the tool compiles a document with references with `--strict` (exit code 0) and writes the numbers; an unknown label is
  a warning with exit code 0 and a file without `--strict`, and an error with exit code 1 and no file with it.

The brace form of diagram fences and the links to headings of other files are in
`PrintMarkLibraryFenceAndLinkParityTests.cs` (`PrintMark-Lib-BraceDiagrams` and `PrintMark-Lib-DocumentWideLinks`):

- `PrintMarkLibraryFenceAndLinkParity_BraceDiagrams_AreFiguresNotListings` and
  `PrintMarkLibraryFenceAndLinkParity_BraceDiagram_IsTheSameFileAsThePlainForm`: five diagrams (Mermaid in both forms,
  PlantUML, `{.puml}`, Vega-Lite) are numbered figures with their captions, no listing and none of the diagram sources
  are printed, a `{#fig:id}` label is the target of a reference, the Pandoc-only attributes are one note of severity
  Info with the code PM0014 and the line, and the brace and the plain form give the same bytes.
- `PrintMarkLibraryFenceAndLinkParity_BraceDiagrams_StructureAndLinks`: five Figure and five Caption elements, the
  reference as a Reference element, link destinations that are resolved, and no accessibility finding.
- `PrintMarkLibraryFenceAndLinkParity_BraceDiagram_BadSourceIsPM0026`: a wrong diagram in the brace form is PM0026, an
  error in a strict project.
- `PrintMarkLibraryFenceAndLinkParity_LinkToHeadingOfOtherFile_GoesToThatHeading`: two links of a strict project to
  headings of another file are link annotations whose destinations are resolved, named by the heading, and on the page
  of that heading, with the link text printed and the links in the structure.
- `PrintMarkLibraryFenceAndLinkParity_DocumentWideLinksOff_LinkToOtherFileIsPM0028`,
  `PrintMarkLibraryFenceAndLinkParity_AnchorOfTwoOtherFiles_IsReportedWithTheFiles`, and
  `PrintMarkLibraryFenceAndLinkParity_PandocDefaults_LinkToHeadingOfOtherFile`: with the key off the same links are
  PM0028 errors; an anchor of two other files is PM0043 and PM0028, with the files named; a Pandoc defaults file gets
  the links.
- `PrintMarkLibraryFenceAndLinkParity_PandocDefaults_AnchorsFirst_LinksToTheFirstFileWithTheAnchor`: a Pandoc defaults
  file with three files that share an anchor is a PM0043 error in a strict build, whose message names the first file in
  document order; with `x-printmark: {anchors: first}` the strict build succeeds with no PM0043 or PM0028, the link
  annotation goes to the heading of that first file, and two compiles give the same bytes.
- `PrintMarkLibraryFenceAndLinkParity_BraceDiagrams_AreDeterministicAndPdfACompliant` and
  `PrintMarkLibraryFenceAndLinkParity_LinksToOtherFiles_AreDeterministicAndPdfACompliant`: two compiles give the same
  bytes, the PDF/A level (a3a, a3b, a3u) and the conformance letter are in the metadata, and there is no PDF/A or
  accessibility finding.

The `mathml` fence is in the same file (`PrintMark-Lib-MathMlFences`):

- `PrintMarkLibraryFenceAndLinkParity_MathMlFences_AreEquationFiguresNotListings`: the two fences of the issue, compiled
  as a strict project, are two Figure elements (alternative texts "MathML equation" and "An equation") with one numbered
  caption, no listing, no MathML text, no report, and no accessibility finding.
- `PrintMarkLibraryFenceAndLinkParity_MathMlFence_IsTheSameFileAsThePicture`: the fence with a caption and a width gives
  the same bytes as `![An equation](x.mml){width=40%}`, and `alt=` is the alternative text of the figure.
- `PrintMarkLibraryFenceAndLinkParity_MathMlFence_CannotBeDrawn_IsPM0026`: text that is not MathML, unfinished MathML,
  and an empty fence are one PM0026 error in a strict project, on the line of the fence, with the source shown as code
  and no Figure element.
- `PrintMarkLibraryFenceAndLinkParity_MathMlFences_AreDeterministicAndPdfACompliant`: two compiles give the same bytes,
  at the PDF/A levels a3a, a3b, and a3u, with the alternative text on both Figure elements and no PDF/A or accessibility
  finding.

#### TeX math

The scenarios are in `PrintMarkLibraryMathTests.cs` (the library, in memory and through a contained scope),
`PrintMarkCompilerMathContextTests.cs` (math in every place that lays text out, and the plain places; the scenarios are
described with the Compiler unit, which verifies them: `PrintMark-Lib-TexMathEveryPlace`, `-TexMathTableRows`,
`-TexMathLinks`, `-TexMathBackground`, and `-TexMathEveryPlaceOutput`, `PrintMark-Lib-TexMathPlainText`, and
`PrintMark-Lib-TexMathReported` and `-TexMathSwitch`), and `MathIntegrationTests.cs` (the tool as a process):

- `PrintMarkLibrary_Math_InMemory_InlineDisplayAndNumberedEquations` (`PrintMark-Lib-TexMath`, `-TexMathNumbered`,
  `-TexMathFormula`, and `-TexMathOutput`, a theory of PDF/A-3a, 3b, and 3u): a chapter with inline equations, an
  unnumbered display equation, two numbered ones, a reference ahead (`@eq:kinetic`), a reference back, and a price
  (`$5, or $6`) compiles in memory, with no file, and no diagnostic; the file has one formula element for each equation
  with the TeX as its alternative text, the numbers `(1)` and `(2)` (and no `(3)`), the references "Equation 2" and
  "Equation 1", the price as text, no finding of the accessibility checker, and the same bytes when compiled again.
- `PrintMarkLibrary_Math_ProjectThroughAScope_IsStrictCleanAndCanBeSwitchedOff` (`PrintMark-Lib-TexMath` and
  `-TexMathOutput` and `PrintMark-Lib-TexMathReported` and `-TexMathSwitch`): a strict PDF/A-3u project that reads its
  file through a contained scope has the same eight formula elements and no diagnostic, and with `canvasnet-math: false`
  in its metadata the same text has no formula, shows `$E = mc^2$` and `$$E = mc^2$$ {#eq:energy}` as typed, reports
  nothing, and has no accessibility finding.
- `PrintMarkTool_Math_StrictPdfA_CompilesWithTheEquationNumbers` (`PrintMark-Lib-TexMath`, `-TexMathNumbered`, and
  `-TexMathOutput`, a theory of three PDF/A levels): the tool compiles a document with equations and references with
  `--strict --pdfa` with exit code 0, nothing on the standard error, the text "see Equation 1 and Equation 2." with the
  numbers `(1)` and `(2)` and the price as text, and the same bytes on a second run.
- `PrintMarkTool_Math_InHeadingTableCaptionTermAndLink_StrictPdfA_CompilesCleanly` (`PrintMark-Lib-TexMathEveryPlace`
  and `-TexMathTableRows`, a theory of three PDF/A levels): the tool compiles a document with an equation in a heading,
  a table header and body cell, a caption, a term, and link text with `--strict --pdfa` with exit code 0 and nothing on
  the standard error (no `PM0045`), and the only dollar signs in the text of the file are those of the title in the
  running header, which is plain text.
- `PrintMarkTool_Math_UnsupportedCommand_IsAWarningAndAnErrorWithStrict` (`PrintMark-Lib-TexMathReported`): an equation
  with an unsupported command is the warning `PM0045` with the file, the line, and the command, exit code 0, and a file
  that shows the TeX source in its place; with `--strict` it is an error, exit code 1, and no file.
- `PrintMarkTool_Math_MetadataOff_LeavesTheDollarSignsAsText` (`PrintMark-Lib-TexMathSwitch`):
  with `canvasnet-math: false` in the metadata of the project, and with `--meta canvasnet-math=false`, both with
  `--strict`, the exit code is 0, `PM0045` is not reported, and the text of the file shows the dollar signs and the TeX
  as typed.

#### Typed files and included files

The scenarios are in `PrintMarkLibraryTypedFilesTests.cs`; they build a project in a scratch folder (or Markdown
sources and files in memory), compile it through the public API, and read the finished PDF file back.

- `PrintMarkLibrary_TypedFiles_Project_ComposesListingsAndFiguresStrictlyAndAccessibly` (`PrintMark-Lib-TypedFiles`,
  `PrintMark-Lib-IncludeFences`, and `PrintMark-Lib-HighlightCCppVhdl`): a strict PDF/A-3 project that lists a Markdown
  file, a C# file with a caption, a label, line numbers, and a highlighted line, a log, a Mermaid diagram, and a VHDL
  file, and whose Markdown file includes a line of the C# file in a fence, compiles with nothing above information; the
  captions are "Listing 1" (the include), "Listing 2", "Listing 3", and "Figure 1" in document order; the references in
  the text read those numbers; the lines of every file are in the text; the log has no heading (a line that starts with
  `#` is text, and the outline holds the one heading of the Markdown file); and the accessibility and the PDF/A checks
  find nothing.
- `PrintMarkLibrary_TypedFiles_AttachedSources_AreTheTextOfCodeAndTextFilesButNotPictures`: the files that the PDF/A
  file embeds are the Markdown, the C file, the log, and the VHDL file by their names, and no picture.
- `PrintMarkLibrary_TypedFiles_Output_IsDeterministic`: two compiles of the same project give the same bytes.
- `PrintMarkLibrary_TypedFiles_IncludeThroughAConfinedScope_RefusesFilesOutsideTheRoots`: through a scope that confines
  file access, an included file inside the folder of the project is shown and one beside the folder (`../secret.txt`) is
  one `PM0053` warning at its fence (an error in a strict project) that names the roots; its text is in no page and in
  no byte of the file.
- `PrintMarkLibrary_TypedFiles_IncludeFromMemoryResources_ReadsTheResolverAndReportsWhenThereIsNone`: with files in
  memory the include is read relative to the name of the source and shown with its caption (C is highlighted), and a
  compilation with no resolver reports the include as unreadable and does not fail.

#### Cancellation and progress

The scenarios are in `PrintMarkLibraryCancellationTests.cs`; they compile documents through the public API (a
three-part project, a long text, two real charts and two pictures through a resolver that cancels) in a scratch folder.
A token is cancelled up front, by a progress callback at a chosen report, or by a resolver when a chosen file is opened,
never by a timer, so each scenario stops at a known place. A cancelled compilation is checked for what it left: a stream
of length 0, no destination file, an existing destination with its old text, and an output folder with no other entry
(no temporary file).

- `PrintMarkLibrary_Cancellation_LoadCancelledBeforeLoad_Throws` and
  `PrintMarkLibrary_Cancellation_LoadCancelledDuringLoad_Throws` (`PrintMark-Lib-Cancellation-LoadToken`, `-BeforeWork`,
  `-NotADiagnostic`; each for `Load`, `Load` with two scopes, and `LoadFiles`): a token that is cancelled before the
  call, or by the resolver of a theme when the loader asks for the image that the theme names, ends the load with an
  `OperationCanceledException` where a live token returns a project (a project with errors, for an empty folder), never
  a project with a diagnostic about the file.
- `PrintMarkLibrary_Cancellation_CompileCancelledBeforeCompile_WritesNothing` (`-CompileToken`, `-BeforeWork`,
  `-NoStreamBytes`, `-NoFile`; all six overloads): a token that is cancelled before the call ends it with an
  `OperationCanceledException` before a single report, and nothing is written.
- `PrintMarkLibrary_Cancellation_CompileCancelledAtEachPhase_ThrowsAndWritesNothing` (`-CompileToken`, `-NoStreamBytes`,
  `-NoFile`, and `PrintMark-Lib-Progress-CancelFromCallback`; the stream and file overloads for sources and for a
  project, with every phase): a class that implements `IProgress<CompileProgress>` synchronously cancels the token at
  the first report of `Parsing`, `Layout`, `Pagination`, `Rendering`, `Checking`, and `Writing`; the call throws the
  `OperationCanceledException`, no later phase is reported, the stream has length 0, and the destination and any
  temporary file are absent.
- `PrintMarkLibrary_Cancellation_CompileCancelledBetweenParts_WritesNothing` (`-AtParts`,
  `PrintMark-Lib-Progress-CancelFromCallback`),
  `PrintMarkLibrary_Cancellation_CompileCancelledMidPageLayout_WritesNothing` and
  `PrintMarkLibrary_Cancellation_CompileCancelledDuringPageRendering_WritesNothing` (`-AtPages`): a cancel at the layout
  of the first part, at the first page that is placed, and at the second page that is drawn stops the compilation there,
  with the work after the cancel never started (the reports show the last stage that was reached).
- `PrintMarkLibrary_Cancellation_CompileCancelledDuringDiagramRendering_WritesNothing` (`-InDiagrams`,
  `-NotADiagnostic`) and `PrintMarkLibrary_Cancellation_CompileCancelledAfterFirstPicture_StopsBeforeTheNextBlock`
  (`-AtBlocks`): a cancel while a real diagram is drawn ends the compilation without a diagnostic and the data of the
  second diagram is never read; a cancel while the first picture is read stops the layout before the second.
- `PrintMarkLibrary_Cancellation_CompileCancelledWhileReadingAnInclude_StopsBeforeTheNextSource` (`-AtFiles`): a cancel
  while the file of the first source's include is read ends the compilation before the file of the second source is
  asked for.
- `PrintMarkLibrary_Cancellation_CompileCancelledAtChecking_WritesNothing` and
  `PrintMarkLibrary_Cancellation_CompileCancelledAtWriting_LeavesTheDestinationUntouched` (`-BeforeWrite`,
  `-NoStreamBytes`, `-ExistingFileUntouched`): a cancel at the report of the checking and at the report of the writing
  (the last point at which the compilation can stop) ends the compilation with nothing written; an existing file holds
  its old text and is the only entry of its folder.
- `PrintMarkLibrary_Cancellation_SharedProject_CancelingOneCompilationLeavesAnotherIntact` (`-Independent`): one
  cancelled compilation of a loaded project does not disturb another, which gives the bytes of an undisturbed one.
- `PrintMarkLibrary_Cancellation_ProgressReportsPhasesPartsAndPagesInOrder` (`PrintMark-Lib-Progress-Phase`, `-Part`,
  `-Page`, `-Order`),
  `PrintMarkLibrary_Cancellation_ProgressWritingIsReportedOnlyByTheOverloadsThatWrite`
  (`-WritingOnlyWhenWriting`), and
  `PrintMarkLibrary_Cancellation_ProgressWithAForwardReference_RepeatsLayoutAndPaginationButNotRendering` (`-Repeat`):
  the reports come in the order of the phases with the part and the page, the writing is reported only by the overloads
  that write, and the layout and the pagination repeat when the layout runs again while the other phases are reported
  once.
- `PrintMarkLibrary_Cancellation_ProgressIsSynchronous_ReportsComeInStepWithTheWork` (`-Synchronous`): the reports and
  the file reads of the compilation go to one log, which shows each report before the work of its phase and the last
  report made when the call returns.
- `PrintMarkLibrary_Cancellation_ProgressAndToken_DoNotChangeTheBytes` (`-NoEffect`) and
  `PrintMarkLibrary_Cancellation_ProgressCallbackThrows_PropagatesAndWritesNothing` (`-CallbackFailure`,
  `-Synchronous`): a callback and a token that is not cancelled change no byte, and a callback that throws ends the
  compilation with its exception and writes nothing.

The write that has started is not interrupted: this is a property of the design (the write of FileScope has no token),
and it is stated in the user guide and the API documentation; no scenario can land a cancel inside the call of the
scope, so the scenarios show that the last check comes before it and that nothing is written when it stops the
compilation. The progress callbacks of these scenarios implement `IProgress<CompileProgress>` and work in `Report`, so
the cancel lands at the boundary of the report; a `Progress<T>` posts its handler to the context that it captured, which
makes the cancellation cooperative (seen at a later boundary), and no scenario depends on it.

The unit requirements (`PrintMark-Compiler-Cancellation-*` and `PrintMark-Compiler-Progress-*`) are proven by the unit
tests of the Compiler (`PrintMarkCompilerCancellationTests.cs` and `CompileControlTests.cs`), not by these scenarios.

#### Binary compatibility

The scenario is in `PrintMarkLibraryBinaryCompatibilityTests.cs`. A program that was built against 0.1.x binds to the
metadata of the library by the exact signature of each method it calls, so the scenario finds the nine overloads of
`Load`, `LoadFiles`, and `Compile` of 0.1.x by name and the exact types of their parameters, as the runtime does, and
calls them as such a program does, through a scratch folder and a real trusted scope.

- `PrintMarkLibrary_BinaryCompatibility_EarlierOverloads_LoadAndCompileTheSameDocument`
  (`PrintMark-Lib-BinaryCompatibility`): a project of three parts is loaded by each of the three earlier ways of
  loading (a project file, a project file with separate host and content scopes, and a list of files), and the project
  and the long sources are compiled by the earlier overloads to bytes, to a stream, and to a file; the nine signatures
  are found, no project has an error, and the bytes of each equal those of the overloads that take a progress callback
  and a token, with more than one page. A removed or changed earlier signature makes the lookup fail, which is the
  failure that a program built against 0.1.x would show as a `MissingMethodException`.

The unit requirements (`PrintMark-Compiler-BinaryCompatibility-*`) are proven by the unit tests of the Compiler
(`PrintMarkCompilerBinaryCompatibilityTests.cs`), not by this scenario.

#### Text inputs

The scenarios are in `PrintMarkLibraryTextInputsTests.cs`, through the public API with real files in a scratch folder
and a trusted scope (`PrintMark-Lib-TextInputs`).

- `PrintMarkLibrary_TextInputs_EveryKindOfInput_ReportsItsEncodingDefectAtItsFileAndLine`: a project reads a Markdown
  file with an invalid byte on line 6 and a fence on line 3 that includes a log of UTF-8 then UTF-16LE, a text file
  with a NUL byte that is listed on line 8 of the project file, a metadata file and a theme file with an invalid byte
  in a comment on line 1, and a UTF-16LE Markdown file with a byte order mark. The compilation succeeds and makes a PDF
  file; it has exactly five `PM0055` warnings, at `a.md` line 3 (naming `inc.log`, its line 2), `a.md` line 6,
  `meta.yaml` line 1, `printmark.yaml` line 8, and `t.yaml` line 1, and one `PM0056` note for the UTF-16 file.
- `PrintMarkLibrary_TextInputs_StrictProject_MakesEveryLoadedDefectAnError`: the same project with `strict: true` has
  four `PM0055` errors (the include is read when the project is compiled), the project has errors, and the converted
  file is still a note.

The unit requirements (`PrintMark-Compiler-TextDecoder`, `PrintMark-Compiler-TextSources`,
`PrintMark-MarkdownParser-IncludeText`, `PrintMark-ProjectLoader-TextInputs`, and `PrintMark-ThemeLayers-TextInputs`)
are proven by the unit tests (`TextDecoderTests.cs` and `PrintMarkCompilerTextEncodingTests.cs`), not by these
scenarios.

#### Custom properties

The scenarios are in `PrintMarkLibraryCustomPropertiesTests.cs`, through the public API, and read the finished file back
with the PDF library (`FindXmpProperty`, `GetXmpProperties`, and `Info.GetCustomEntries`)
(`PrintMark-Lib-CustomProperties` and `PrintMark-Lib-CustomPropertiesPdfA`).

- `PrintMarkLibrary_CustomProperties_FrontMatterFacts_AreReadBackExactlyFromXmp`: the front matter of a report has three
  facts (two of them templates over `{docnumber}` and `{version}`); each reads back exactly from XMP under the default
  namespace, the file has three properties in that namespace and no custom entry of the information dictionary, and
  nothing above information is reported.
- `PrintMarkLibrary_CustomProperties_HostFactsAlsoInInfo_AreReadBackFromBothPlaces`: a host gives a digest and a build
  number in `CompileOptions.CustomProperties` with `CustomPropertiesInInfo`; the host digest wins over the front matter,
  the facts read back from XMP, and four custom entries (the two of the host and the other two of the front matter) read
  back from the information dictionary.
- `PrintMarkLibrary_CustomProperties_PdfA3EachLevel_IsValid` (six rows): each PDF/A-3 level, with and without the copy,
  compiles with no diagnostic above information, no `PM0034`, and no `PM0011`, and the PDF/A and accessibility checkers
  find nothing in the file.
- `PrintMarkLibrary_CustomProperties_UrnNamespace_RoundTripsAndIsDeclaredInTheExtensionSchema`: a host gives a `urn:`
  namespace and a PDF/A-3b file is compiled; the fact reads back with `FindXmpProperty` under that namespace, not under
  the default one, the PDF/A checker finds nothing, and the XMP packet declares the namespace in its extension schema.
- `PrintMarkLibrary_CustomProperties_SignedOutput_KeepsTheFacts`: the file is signed with a self-signed certificate
  after it is compiled; the signature verifies (intact, covering the whole file) and the facts read back from both
  places.
- `PrintMarkLibrary_CustomProperties_SameInput_GivesIdenticalBytesAndNoFactsChangeNothing`: the same input gives the
  same bytes twice, and a document without facts has the same bytes with and without the options.
- `PrintMarkLibrary_CustomProperties_InvalidFact_FailsTheResultWithTheLocation`: a fact name with a space is a `PM0059`
  error at `report.md` line 4, the result is not a success, and the PDF file is still produced.

The unit requirements (`PrintMark-Project-CustomProperties`, `PrintMark-Compiler-CustomProperties`,
`PrintMark-Compiler-CustomPropertyCodes`, `PrintMark-Rendering-CustomProperties`, and the others under the two system
requirements) are proven by the unit tests of the units. The sample `formal-report` has a `custom-properties` block with
two facts written to XMP only, so the veraPDF step of the build, which compiles the samples at PDF/A-3 and judges them
with an independent validator, is the evidence of the extension schema description that only CI can give.
