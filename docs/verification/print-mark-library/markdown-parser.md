## MarkdownParser Verification

This document describes the unit-level verification strategy for the `MarkdownParser` unit.

### Verification Approach

The unit is verified by unit tests that call `MarkdownParser.Parse` with Markdown text and assert on the returned
document model, the front matter, and the diagnostics: `MarkdownParserTests.cs` (blocks, inlines, links, headings,
sources), `MarkdownParserTableTests.cs` (tables and captions), `MarkdownParserFigureTests.cs` (figures and diagrams),
`MarkdownParserPictureFragmentTests.cs` (the fragment and the attributes of a picture),
`MarkdownParserPictureAttributesTests.cs` (the options of a picture and the attributes that nothing reads),
`MarkdownParserMathTests.cs` (TeX math: the rules of the dollar signs, display equations and their labels, the split of
a paragraph, the places where math is read, and the switch that turns it off),
`MarkdownParserSyntaxTests.cs` (definition lists, task lists, scripts, and the colon captions of tables),
`MarkdownParserPandocTests.cs` (the Pandoc constructs: fancy lists, heading attributes, page breaks, line blocks, and
spans with attributes), `MarkdownParserPandocTableTests.cs` (the simple, headerless, and multiline tables),
`MarkdownParserIncludeTests.cs` (the files of fenced `include=` blocks, read through an `IncludeReader` over files in
memory, and the sources that hold a listing or a figure), and, from
other test files of the repository that exercise the parser, `Navigation/MarkdownParserLinkTests.cs` (links between
files, with the link targets made from source names, a base address, and strict mode) and `CodeBlockTests.cs` (fence
attributes and fenced divs). Nothing is mocked: the unit has no injectable dependencies, Markdig (the runtime OTS item
it uses) is exercised for real because the behavior under test is the conversion of Markdig's real syntax tree, and the
link targets are real `LinkTargets` objects built from the names of the sources. Tests build their expectations with the
model types of the `DocumentModel` unit, which is a documented dependency. Markdig itself is verified separately in
`OtsSoftwareTests` (see *Markdig Verification*).

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

### Acceptance Criteria

All scenarios below pass on every target framework. Each scenario asserts the model (kinds, text, levels, lines, source
names, destinations, options) and the diagnostics (code, severity, source name, line) exactly, so a wrong construct, a
lost word, a wrong line, a link that goes to the wrong place, a link that cannot be resolved and is not an error in
strict mode, or a missing or extra diagnostic is a failure.

### Test Scenarios

#### Sources and Locations

- `MarkdownParser_Parse_NoSources_ReturnsEmptyDocument`: an empty list gives an empty document.
- `MarkdownParser_Parse_BlankText_ReturnsNoBlocks`: empty and whitespace-only text give no blocks and no diagnostics.
- `MarkdownParser_Parse_NullSources_ThrowsArgumentNullException` and
  `MarkdownParser_Parse_NullElement_ThrowsArgumentException`: null input is rejected.
- `MarkdownParser_Parse_MultipleSources_ConcatenatesInOrder`: two sources give their blocks in order with their own
  source names and lines, and heading identifiers stay unique across the sources.
- `MarkdownParser_Parse_Paragraphs_ReturnsBlocksWithOneBasedLines`: blocks report one-based start lines.
- `MarkdownParser_Parse_FrontMatter_IsSkippedAndLinesStayCorrect`: front matter is skipped silently and the following
  heading keeps its source line.
- `MarkdownParser_Parse_FrontMatter_SurfacedWithOffsetAndNotPrinted`: the front matter text and its line offset are
  handed to the caller and are not part of the document.
- `MarkdownParser_Parse_MultipleSources_DiagnosticsNameTheirSource`: a warning names the source and line that caused it.
- `MarkdownParser_Parse_InlineDiagnostics_NameTheLineOfTheConstruct`: constructs on the second and third line of one
  paragraph, in a quotation, and in a list item are reported at their own lines (image, inline HTML, link target, and
  footnote reference), not at the line where the block starts.

#### Blocks

- `MarkdownParser_Parse_AtxHeadings_ReturnsLevelsOneToSix` and
  `MarkdownParser_Parse_SetextHeadings_ReturnsLevelsOneAndTwo`: both heading styles with their levels and text.
- `MarkdownParser_Parse_HeadingIds_AreSlugsMadeUnique` and
  `MarkdownParser_Parse_HeadingIds_PunctuationOnlyHeadingsAreUnique`: punctuation, repeated headings, repeated hyphens
  (`A  --  B` gives `a------b`, the hyphen run is preserved), and headings without letters or digits (including an
  empty heading and a heading named `Heading`, across two sources), all with distinct, non-empty identifiers.
- `MarkdownParser_Parse_HeadingIdAndAnchor_UseTheSameSlugAlgorithm` (in `Navigation/MarkdownParserLinkTests.cs`): a
  heading with a hyphen run gets an identifier equal to the anchor of the GitHub slug, and a link written with that
  anchor resolves to the heading.
- `MarkdownParser_Parse_AnchorInSameFile_LinksToHeadingDestination` and
  `MarkdownParser_Parse_AnchorVariants_StillResolve`: the anchor and destination of a heading, with a custom identifier,
  other case, and percent escapes.
- `MarkdownParser_Parse_BulletList_ReturnsTightBulletedList`,
  `MarkdownParser_Parse_OrderedList_KeepsStartNumberAndLooseness`, and
  `MarkdownParser_Parse_NestedList_IsContainedInItem`: lists, start numbers, looseness, and nesting.
- `MarkdownParser_Parse_BlockQuote_ContainsNestedBlocks`: a quotation holding a paragraph and a list.
- `MarkdownParser_Parse_FencedCode_KeepsTextAndLanguage`,
  `MarkdownParser_Parse_FencedCodeWithAttributes_KeepsOnlyFirstWordAsLanguage`,
  `MarkdownParser_Parse_IndentedAndPlainFencedCode_HaveNoLanguage`, and
  `MarkdownParser_Parse_CodeWithWindowsLineEndings_NormalizesToLineFeeds`: code text, the language as the first word of
  the info string, and line endings.
- `MarkdownParser_Parse_CodeWithLoneCarriageReturns_NormalizesToLineFeeds`: a lone carriage return, in a fenced block
  and next to a line feed, becomes a line feed and the trailing blank lines are removed.
- `MarkdownParser_Parse_FenceAttributes_AreReadAsOptions` (in `CodeBlockTests.cs`): a plain fence has no options; an
  attribute block gives the language and the font size, line numbers and first line, highlighted ranges, wrapping, and
  caption; a word followed by braces gives options too.
- `MarkdownParser_Parse_FencedDiv_BecomesAdmonition` (in `CodeBlockTests.cs`): the kind from the first word, the custom
  style (in lower case, spaces as hyphens), or the class, and an optional title.
- `MarkdownParser_Parse_ThematicBreak_ReturnsBreakBetweenParagraphs`: a rule between two paragraphs.

#### Tables

- `MarkdownParser_Table_PipeTable_ReadsHeaderBodyAndAlignment` and
  `MarkdownParser_Table_NoAlignmentColons_DefaultAlignment`: header row, body rows, and the alignment of each column, or
  the default.
- `MarkdownParser_Table_CellFormatting_KeptAsInlines`: emphasis and links inside cells.
- `MarkdownParser_Table_GridTable_ReadsHeaderAndBody` and `MarkdownParser_Table_GridTableColumnSpan_SpansColumns`: the
  header above the double rule, and a cell that spans two columns.
- `MarkdownParser_Table_HeaderOnly_HasNoBody`: a table without body rows.
- `MarkdownParser_Table_RelativeWidths_OnlyWhenALineIsLong`: widths from the separator dashes only when a line is longer
  than the limit.
- `MarkdownParser_Table_SeparatorDashes_CarryARatioOnlyWhenTheyDiffer` (`PrintMark-MarkdownParser-TableWidthsAuto`): a
  table with a line over 72 characters and a separator of equal dashes (`| --- | --- | ---: | --- |`, `|---|---|`,
  `|:-|:-|-:|:-:|`, six dashes each) or of at most three dashes each (`|-|--|---|--|`) gets no relative widths, and one
  with distinct counts (`|----|------------|----|---|`, `| - | ---------- | - | - |`) gets them for every column.
- `MarkdownParser_Table_SeparatorDashes_RatiosInQuoteListAndWithEscapedPipe` (`PrintMark-MarkdownParser-TableWidths`,
  `PrintMark-MarkdownParser-TableWidthsAuto`): the 11:3 dashes of a table in a block quote, in a list item, and with an
  escaped pipe in a cell give the widths 11/14 and 3/14 as a plain table does, and equal dashes in a block quote give
  none.
- `MarkdownParser_Table_SeparatorDashes_GridTableUnchanged` (`PrintMark-MarkdownParser-TableWidthsAuto`): the ruler of a
  grid table is not read as a separator row.
- `MarkdownParser_Table_BlockContentInCell_PlainTextWithInfo`: block content in a cell is plain text with one `PM0001`
  Info.
- `MarkdownParser_Table_RowSpan_FallsBackToOneRowAndReportsInfo`: a grid table whose first cell covers two rows gives
  one table whose cells keep their content in their own rows, and exactly one `PM0001` Info with the source and a line;
  a table with a column span only gives no such diagnostic.
- `MarkdownParser_Parse_Table_BecomesTableBlockWithoutDiagnostics`: a plain table gives a table block and no diagnostic.
- `MarkdownParser_Table_CaptionBefore_BecomesCaption`, `MarkdownParser_Table_CaptionAfter_ColonFormAndLabelDropped`,
  `MarkdownParser_Table_NoCaption_StaysNullAndPlainParagraphKept`, and
  `MarkdownParser_Table_CaptionBetweenTables_BelongsToPrecedingTableWithoutCaption`: the caption forms, the dropped
  label, a paragraph that is not beside a table, and the nearest table.

#### Figures and Diagrams

- `MarkdownParser_Figure_StandaloneImage_AltTextIsCaptionAndAlt`, `MarkdownParser_Figure_NoAlt_TitleIsCaption`,
  `MarkdownParser_Figure_NoAltNoTitle_IsDecorative`, and `MarkdownParser_Figure_FormattedAlt_CaptionKeepsFormatting`:
  the caption and alternative text of a lone image.
- `MarkdownParser_Figure_PandocAttributes_ReadWidthAndHeight` and
  `MarkdownParser_Figure_PandocAttributes_BothAndInvalid`: the size attributes, also together and invalid.
- `MarkdownParser_Figure_NotAlone_StaysParagraph`: two images, or text around an image, make no figure but a paragraph
  with inline images.
- `MarkdownParser_Parse_PictureAddress_SplitsTheFragmentAtTheFirstHash`,
  `MarkdownParser_Parse_PictureAddress_DecodesThePathButNotTheFragment`, and
  `PictureRef_DisplayPath_NamesThePathAndTheFragment` (in `MarkdownParserPictureFragmentTests.cs`): the address of a PDF
  page, a slide, a Visio page (vsdx and vsdm), a model, an equation, and a chart is split at its first hash into the
  path (percent-decoded, the kind read from it alone, in any case) and the fragment (as written); a `#` in a file name
  is `%23`; an empty fragment is none.
- `MarkdownParser_Parse_PictureAttributes_KeepsTheParametersInOrderAndCase`,
  `MarkdownParser_Parse_PictureFragmentAndAttributes_BothKept`, and
  `MarkdownParser_Parse_InlinePicture_KeepsTheFragmentAndTheAttributes`: the parameters after an image (`page`,
  `view`, `define-NAME`, `param-NAME`, ...) are kept in order and case, beside the size and caption attributes, for a
  figure and an image in a line of text, and the fragment and the attributes are both kept.
- `MarkdownParser_Parse_RemotePictureWithFragment_StillNeverFetched`: a remote address with a fragment is still text
  with `PM0002`.
- The attributes after a picture (`PrintMark-MarkdownParser-PictureAttributes`, `-PictureAttributesUnknown`, and
  `-PictureAttributesPandocOnly`, in `MarkdownParserPictureAttributesTests.cs`):
  `MarkdownParser_Parse_FigureWithPictureOptions_KeepsThemAndReportsNothing` (each of `theme`, `scale`, `size`,
  `background`, `param-NAME`, `define-NAME`, `display`, `page`, `slide`, the view parameters, and a name in capitals is
  kept in order and case, with nothing reported), `MarkdownParser_Parse_AttributesOfPrintMark_AreNotUnknown` (`width`,
  `height`, `alt`, `caption`, an id, a class, and the word `draw` of a model fence are not unknown, for a figure, an
  image in a line of text, and both forms of a fence), `MarkdownParser_Parse_UnknownAttribute_IsPM0044` (an unknown
  attribute is PM0044 for a figure, an image in a line of text, and a fence in both forms, naming the attribute and what
  it belongs to and listing what a picture takes, a warning, and an error when the project is strict, with the line, and
  the option that is read is not named), `MarkdownParser_Parse_SeveralUnknownAttributes_AreOneDiagnosticNamingEach` (one
  diagnostic names each attribute once, in the order and case written, with a bare word, at the line of the picture),
  `MarkdownParser_Parse_PandocOnlyAttributesWithAnUnknownOne_KeepTheirNote` and
  `MarkdownParser_Parse_ImageClassOnAnImage_IsUnknown` (`imageClass` and `format` stay an Info PM0014 on a fence beside
  an unknown attribute, `background` is an option, and `imageClass` on an image is unknown),
  `MarkdownParser_Parse_RemoteImageWithUnknownAttribute_IsReportedOnceAsTheLostPicture` (an image written as text is
  reported once as the lost picture, not for its attributes), and
  `MarkdownParser_Parse_FragmentParameters_AreLeftToCanvasNet` (the fragment of the address is not an attribute: the
  parser reports nothing for it).
- The `dpi` of a page picture (`PrintMark-MarkdownParser-PictureDpi`, in `MarkdownParserPictureAttributesTests.cs`):
  `MarkdownParser_Parse_DpiOfAPagePicture_IsKeptAndReportsNothing` (`{page=1 dpi=96}` of the issue, 36, 1200, a
  fraction, capitals, a slide, a Visio page, an image in a line of text, and a fragment, kept with nothing reported even
  in a strict project), `MarkdownParser_Parse_DpiOutOfRangeOrNotANumber_IsPM0044` (35, 35.9, 1201, 0, a negative value,
  and a word are PM0044 that names the value, says what is wrong and that the figure style is used, with the line, a
  warning, and an error when strict, and are not kept), `MarkdownParser_Parse_DpiOnAPictureWithoutResolution_IsPM0044`
  (a PNG file, an SVG file, a diagram, a fence, and an equation say which kinds take it), and
  `MarkdownParser_Parse_DpiWrittenTwice_ReportsTheBadOneAndKeepsTheGoodOne`.
- `MarkdownParser_Parse_OpenScadFenceWithDraw_IsAModelFigure`,
  `MarkdownParser_Parse_OpenScadFenceWithoutDraw_StaysCode`,
  `MarkdownParser_Parse_DiagramFenceParameters_ArePictureOptionsNotIgnored`, and
  `MarkdownParser_Parse_MermaidFenceWithTheme_PassesTheTheme`: an `openscad` fence is a model figure only with the class
  or word `draw`, the picture parameters of a fence are passed on and not reported as ignored, and the attributes that
  only a Pandoc filter reads still are.
- `MarkdownParser_Figure_RemoteImage_NotFetchedAndReported`,
  `MarkdownParser_Figure_RemoteAndCellImage_PM0002_ErrorInStrict`, and `MarkdownParser_Figure_Extension_LowerCase`: a
  remote image is text with `PM0002` (an error in a strict project); the kind of a picture from its extension and a
  decoded path.
- `MarkdownParser_Figure_InlineImage_IsInlineImageWithoutReport`,
  `MarkdownParser_Figure_InlineImage_AltFallsBackToTitleThenNothing`,
  `MarkdownParser_Figure_InlineImageAttributes_ReadWidthAndHeight`, and
  `MarkdownParser_Parse_Image_BecomesInlineImageOrAltTextWithWarning`: a local image in the text of a paragraph is an
  inline image with its alternative text (else the title, else none) and the size of its attributes, and is not
  reported; a remote one is its text with `PM0002`.
- `MarkdownParser_Figure_InlineImageWhereNotPlaced_AltTextAndWarning`: an image in a table cell, a heading, a link, or
  with an empty address is written as its alternative text and reported once.
- `MarkdownParser_Figure_DiagramFence_BecomesFigure`, `MarkdownParser_Figure_DiagramAttributes_CaptionAndWidth`,
  `MarkdownParser_Figure_DiagramAltAttribute_UsedAsAlt`, `MarkdownParser_Parse_DiagramFence_FallbackHasNoCodeOptions`,
  and `MarkdownParser_Figure_OtherCode_Unchanged`: the diagram languages, their attributes and fallback, and the code
  blocks that stay code.

#### Inlines and Links

- `MarkdownParser_Parse_InlineFormatting_MapsToModelKinds` and `MarkdownParser_Parse_NestedEmphasis_KeepsNesting`:
  emphasis, strong, strikethrough, code spans, and nesting.
- `MarkdownParser_Parse_LineBreaks_DistinguishSoftAndHard`: wrapped lines, two-space breaks, and backslash breaks.
- `MarkdownParser_Parse_EscapesAndEntities_AreResolvedIntoOneTextRun`: escapes and entities merge into one text run.
- `MarkdownParser_Parse_Span_InParagraphHeadingAndList` (`PrintMark-MarkdownParser-Spans`): `[text]{.class}` in a
  paragraph, a heading, and a list item is a span with its class and the text around it kept in order, with no
  diagnostic.
- `MarkdownParser_Parse_Span_InHeading_IdentifierAndAnchorFollowTheWords`
  (`PrintMark-MarkdownParser-Spans-HeadingAnchor`): the heading reads "Notes on spans" with the anchor `notes-on-spans`,
  and a link to that anchor goes to the destination of the heading.
- `MarkdownParser_Parse_Span_WithEmphasisCodeAndLink` (`PrintMark-MarkdownParser-Spans-Nesting`): a span holds text,
  emphasis, a code span, and a link in order, and a span inside strong text stays inside it.
- `MarkdownParser_Parse_Span_NestedAndAdjacent` (`PrintMark-MarkdownParser-Spans-Nesting`): a span in a span and two
  spans that follow each other directly have their own classes and the plain text of all of them is the words as
  written.
- `MarkdownParser_Parse_Span_AfterAnUnclosedBracket_IsFoundAndKeepsTheBracket`
  (`PrintMark-MarkdownParser-Spans-Nesting`): a span after a bracket that was never closed is found, the bracket stays
  in the text, and nothing is reported.
- `MarkdownParser_Parse_Span_UnmatchedOrEscaped_StaysText` (`PrintMark-MarkdownParser-Spans-Preservation`): escaped
  brackets, a gap between the bracket and the braces, a marker without an opener, classes that start with a digit, are
  empty, or have a space, an empty span, and a marker with an escaped brace (`[x]\{.c}` and `[x]{.c\}`), dot
  (`[x]{\.c}`), or name character (`[x]{.a\-b}`, `[x]{.\c}`) each stay one text run, with the escaped characters as the
  reader sees them (`[x]{.c}`, `[x]{.a-b}`) and a backslash that escapes nothing kept, and with no diagnostic.
- `MarkdownParser_Parse_Span_EscapedBracketsNextToASpan_StayTextAndTheSpanForms`
  (`PrintMark-MarkdownParser-Spans-Preservation`): in one paragraph, escaped brackets and an escaped brace stay text
  (`[a]{.c}` and `[x]{.c}`) while the unescaped `[b]{.c}` between them is a span.
- `MarkdownParser_Parse_Span_FieldBracesInText_AreUntouched` (`PrintMark-MarkdownParser-Spans-Preservation`): `{title}`,
  `{version}`, and `{x}` around a span stay text.
- `MarkdownParser_Parse_Span_NextToAnInlineImage_StillDropsTheImageAttributes`
  (`PrintMark-MarkdownParser-Spans-ImageAttributes`): the attributes after an inline image are still dropped with the
  image (which is now an inline image and is not reported) in a paragraph that holds a span.
- `MarkdownParser_Parse_NoSpanMarker_ConvertsAsBefore` (`PrintMark-MarkdownParser-Spans-Compatibility`): a paragraph
  with a bracket, braces, a dot in braces, a link, and a code span that holds a marker gives text, one link, and one
  code span with its text as written, no span, and no diagnostic.
- `MarkdownParser_Table_Span_InCellHeaderAndCaption` (`PrintMark-MarkdownParser-Spans-Tables`): a span in a body cell, a
  header cell, and the caption of a table is kept and the caption reads without the markers.
- `MarkdownParser_Parse_AbsoluteLinks_BecomeLinksWithNormalizedAddresses`,
  `MarkdownParser_Parse_LinkWithoutText_ShowsAddress`, and
  `MarkdownParser_Parse_ReferenceLink_ResolvesDefinitionAndHidesIt`: links, autolinks, bare addresses, mail addresses,
  empty link text, and reference definitions.
- `MarkdownParser_Parse_RelativeAndAnchorLinks_BecomeTextWithWarnings`,
  `MarkdownParser_Parse_UnsafeScheme_BecomesTextWithWarning`, and
  `MarkdownParser_Parse_UnsupportedLinkWithoutText_ShowsTargetAsText`: other targets become text with `PM0006` on the
  right line, and the target itself when the link has no text.
- `MarkdownParser_Parse_LinkToLaterFile_ResolvesAnchor`, `MarkdownParser_Parse_LinkToFile_GoesToFirstHeading`,
  `MarkdownParser_Parse_ParentFolderPath_ResolvesAgainstLinkingFile`, and
  `MarkdownParser_Parse_LinksInContainers_AreResolved` (in `Navigation/MarkdownParserLinkTests.cs`): forward links,
  links to a file, paths with parent folders, and links inside lists, tables, and headings.
- `MarkdownParser_Parse_UnknownAnchor_WarnsAndKeepsText`, `MarkdownParser_Parse_UnknownAnchorStrict_IsError`, and
  `MarkdownParser_Parse_LinkToFileWithoutHeading_Warns`: links that cannot be found, with the source and line, the
  severity in strict mode, and the text kept.
- `MarkdownParser_Parse_UnresolvedLinkTargetStrict_IsErrorAndLaxIsWarning` (a file outside the document without a base
  address, an unsafe scheme, and an absolute path): the same target is `PM0006` as an Error in strict mode and as a
  Warning otherwise, with the text kept; `MarkdownParser_Parse_ResolvedLinksStrict_ReportNothing`: in strict mode a link
  that resolves (a file outside the document under a base address, and a web address) reports nothing.
- `MarkdownParser_Parse_FileOutsideDocument_WithoutBaseUrl_Warns` (the message asks to set `link-base-url`),
  `MarkdownParser_Parse_FileOutsideDocument_WithBaseUrl_BecomesAbsoluteLink`,
  `MarkdownParser_Parse_PathOutsideRoot_StaysUnsupported` (a rooted and a drive-letter path), and
  `MarkdownParser_Parse_ExternalAndUnsafeSchemes_AreAsBefore`: files outside the document with and without a base
  address, paths that cannot be addressed, and the unchanged handling of web, mail, and unsafe targets.
- `MarkdownParser_Parse_ParentFolderFileOutsideProject_WithBaseUrl_ResolvesAgainstBase`,
  `MarkdownParser_Parse_MissingFileOutsideProject_WithBaseUrl_ResolvesAgainstBase`,
  `MarkdownParser_Parse_TwoLevelsUpFromSubfolder_WithBaseUrl_ResolvesAgainstBase`, and
  `MarkdownParser_Parse_OutsideProjectWithFragment_KeepsFragment` (cases A, B, and F of issue 79 and the fragment): a
  target outside the project folder, present or not, resolves against the base address as a relative reference with
  `..`, keeps its fragment, and reports nothing even in strict mode.
- `MarkdownParser_Parse_TargetsWithoutAddress_WithBaseUrl_StayUnsupported` (a theory: empty, rooted, UNC, drive-letter,
  and other-scheme targets): PM0006 with the generic message, which does not ask to set `link-base-url`.
- `MarkdownParser_Parse_PercentEncodedTargetsWithoutAddress_StayUnsupported` (a theory: encoded rooted, UNC,
  backslash, drive-letter, `ftp:`, and `javascript:` targets, one with a malformed escape and one with an encoded
  leading space): with a base address each is PM0006 as an Error in strict mode and a Warning otherwise, and never a
  link; `MarkdownParser_Parse_PercentEscapesInsideRelativePath_ResolveAgainstBase`: an encoded slash and space inside
  a relative path still resolve against the base address.

#### Pandoc Constructs

- `MarkdownParser_Parse_FancyList_HasStyleStartAndItems` (a theory, `PrintMark-MarkdownParser-FancyLists`): a list of
  each family (`(a)`, `b)`, `A.`, `i.`, `(IV)`, `(3)`, `#.`) is one numbered list of three items with the numbering,
  delimiter, and start of its first item, and no diagnostic.
- `MarkdownParser_Parse_OrdinaryOrderedList_KeepsDecimalPeriod`: a `3)` list has the decimal numbering with a period
  and the start 3, as before.
- `MarkdownParser_Parse_FancyListAfterParagraphText_StaysParagraph`: a marker straight after paragraph text is one
  paragraph that still holds the marker text.
- `MarkdownParser_Parse_NestedFancyList_HasItsOwnStyle` and `MarkdownParser_Parse_AdjacentFancyLists_StayApart`: a
  lettered list inside an item of a numbered list has its own style; four lists that follow each other with different
  styles (also with the same delimiter) stay four lists with their items.
- `MarkdownParser_Parse_SolitaryFancyMarker_StaysAParagraph` (a theory over seven sentences): a paragraph that starts
  with `(a)`, `(1)`, `a)`, `i.`, `I.`, `(i)`, or the initial `J.  Smith` is one paragraph with the text as written and
  no diagnostic.
- `MarkdownParser_Parse_HeadingDash_NotInTextSlugOrAnchor`,
  `MarkdownParser_Parse_HeadingUnnumberedClassWithId_KeepsIdAndFlag`, `MarkdownParser_Parse_HeadingUnlisted_Flag`, and
  `MarkdownParser_Parse_HeadingBraceWordWithoutAttributes_StaysText` (`PrintMark-MarkdownParser-HeadingAttributes`):
  `{-}` and `{.unnumbered}` are not in the text, the identifier, or the anchor and clear `Numbered`; `{#id}` is the
  anchor; `{.unlisted}` clears `Listed`; `{Placeholder}` stays in the text with both flags set.
- `MarkdownParser_Parse_HeadingUnknownClass_InfoPM0051OncePerName`: an unknown class and a pair are each reported once
  as `PM0051` with the severity Info and the line of the first heading that has them, and are not in the text.
- `MarkdownParser_Parse_PageBreakVariants_AllSpellings_BecomePageBreak` (a theory over eight spellings) and
  `MarkdownParser_Parse_PageBreakInsideText_StaysText`: the page break block on the line of the marker between two
  paragraphs with no diagnostic; a marker among words, and a marker on the line after text, stay text.
- `MarkdownParser_Parse_LineBlock_KeepsBreaksAndLeadingSpaces`,
  `MarkdownParser_Parse_LineBlockContinuationLine_JoinsPreviousLine`,
  `MarkdownParser_Parse_LineBlockInlineFormatting_Kept`, and
  `MarkdownParser_Parse_PipeTableLookingLines_AreNotALineBlock`: lines joined by hard breaks without the bars, the
  indent as no-break spaces, a line without a bar joined to the line before, a lone bar as an empty line, formatting
  kept, and a real table and a bar without a space left alone.
- `MarkdownParser_Parse_SpanStyleAttribute_TextKeptInfoPM0051`,
  `MarkdownParser_Parse_SpanClassWithStyle_AppliesClassDropsStyle`, `MarkdownParser_Parse_SpanFieldBraces_StayText`, and
  `MarkdownParser_Parse_SpanInHeading_AnchorUsesText`: a span with a style prints its words and gives one `PM0051` Info;
  the class of a span with an identifier and a pair is kept and the two others are reported once each; `[x]{field}`,
  `[y]{-}`, and `[z]{}` stay text with no diagnostic; the anchor of a heading with such a span is made from the words.
- `MarkdownParser_Parse_PandocConstructs_AreDeterministic`: parsing the same text twice gives the same blocks and
  diagnostics.

#### Pandoc Tables

- `MarkdownParser_Parse_SimpleTable_IsTableBlockNotHeading` (`PrintMark-MarkdownParser-PandocTables`): a simple table
  between two paragraphs is one table block of three columns with the header and two rows, on its first line, with no
  heading, no rule, and no diagnostic.
- `MarkdownParser_Parse_CellInlines_EmphasisLinkSpan`: the cells of a row hold emphasis, a link, code, and a span.
- `MarkdownParser_Parse_HeaderlessTable_EmptyHeader`: a headerless table has no header row and its rows are the body.
- `MarkdownParser_Parse_CellThatLooksLikeABlock_IsKeptAsText`: cells that start with a number sign, a bullet, and a
  quotation mark are plain text.
- `MarkdownParser_Parse_TableCaption_BeforeAndAfter_AreAttached`: a caption paragraph after the table (with a trailing
  `{#tbl:id}`) and one before it are the caption of the one table, and no paragraph is left over.
- `MarkdownParser_Parse_Widths_OnlyForMultilineOrLongLines`: a short simple table has no widths, a multiline table has
  the widths of its dashes, and a simple table with a line of more than 72 characters has widths.
- `MarkdownParser_Parse_Alignment_ReachesTheColumns`: right, left, default, and center reach the columns.
- `MarkdownParser_Parse_CellDiagnostic_NamesTheLineOfTheRow`: a remote image in a cell is reported as `PM0002` on the
  line of its row.
- `MarkdownParser_Parse_MultilineTableContinuationLine_IsOneCellOfOneRow`: the cell of a multiline table that wraps over
  two source lines is one cell of one body row, the widths of the dashes and the alignment of the header are kept, and
  nothing is reported.
- `MarkdownParser_Parse_IncompleteTable_PM0050_WarningAndErrorInStrict` (a theory,
  `PrintMark-MarkdownParser-PandocTablesReported`): a header and dashes without a row stay text and give one `PM0050` on
  the first line, a warning normally and an error in strict mode, with a message that names the help card
  `markdown/tables`.
- `MarkdownParser_Parse_UnrecognizedTable_NeverMakesAHeading`: text that is not aligned with the dashes makes no heading
  and no table, and is reported.
- `MarkdownParser_Parse_SetextHeadingAndRule_AreNotTables`: a heading underlined with dashes and a rule of single dashes
  are a heading and a rule, with no diagnostic.

#### Unsupported Constructs and Robustness

- `MarkdownParser_Parse_HtmlBlock_KeepsTextWithWarning`, `MarkdownParser_Parse_HtmlComment_IsDroppedWithoutWarning`,
  and `MarkdownParser_Parse_InlineHtmlComment_IsDroppedWithoutWarning`: the text of an HTML block kept without its
  tags, block and inline comments silent, `PM0003` and `PM0004` as warnings (none for a comment next to a tag).
- `MarkdownParser_Parse_InlineHtml_KnownElementsWithoutStyle_DropTagsKeepTextWithWarnings`: the tags of `span`, `u`,
  `font`, `small` (also in capitals), `mark`, `a`, and `img` are dropped, the words stay as one run, and each tag gives
  a `PM0004` warning.
- `MarkdownParser_Parse_InlineHtml_StyleElements_BecomeStyles`: `b`/`strong`, `i`/`em`, `del`, and `code` pairs become
  bold, italic, strikethrough, and code (the entity inside code is resolved), a nested pair is nested, and every tag is
  reported.
- `MarkdownParser_Parse_InlineHtml_UnpairedStyleTags_AreDropped`: an opening tag with no closing tag and a closing tag
  with no opening tag lose only the tag.
- `MarkdownParser_Parse_InlineHtml_SupAndSub_AreDrawnLikeTheMarkdownForms` (`PrintMark-MarkdownParser-HtmlScriptTags`):
  the reproduction of #67 (`10<sup>7</sup> s<sup>-1</sup>` and `H<sub>2</sub>O` in table cells, a paragraph with the
  HTML and the Pandoc forms) gives `Superscript` and `Subscript` inlines around unchanged text and no diagnostic.
- `MarkdownParser_Parse_InlineHtml_SupAndSub_KeepNestedContent` (`PrintMark-MarkdownParser-HtmlScriptTags`): Markdown
  strong inside a `sup`, white space inside it, a `sup` inside a `sub`, and capital letters give the nested inlines.
- `MarkdownParser_Parse_InlineHtml_SupAndSub_WorkInHeadingLinkEmphasisAndCells`
  (`PrintMark-MarkdownParser-HtmlScriptTags`): scripts in a heading, link text, emphasis, strong text, and pipe-table
  header and body cells, with no diagnostic.
- `MarkdownParser_Parse_InlineHtml_DrawnElements_AreSilentUnlessUnpaired` (`PrintMark-MarkdownParser-HtmlScriptTags`):
  `del`, `s`, and `strike` pairs are `Strikethrough` with no diagnostic; an unpaired `<sup>` and a stray `</sub>` or
  `</s>` are dropped, keep the text, and give one `PM0004` each that names the tag and the missing partner.
- `MarkdownParser_Brackets_UnmatchedBeforeLink_AreLiteralWithoutReport` (`PrintMark-MarkdownParser-LiteralBrackets`):
  the reproduction of #68: the interval brackets of both paragraphs are text, the link of the second is a `Link`, and
  nothing is reported.
- `MarkdownParser_Brackets_UnmatchedBeforeLink_KeepTheBracketAndWhatFollows`
  (`PrintMark-MarkdownParser-LiteralBrackets`): two unmatched brackets, an image opener, an undefined reference, an
  escaped bracket, and brackets around emphasis give the plain text as typed with the link kept and no diagnostic.
- `MarkdownParser_Brackets_UnmatchedBeforeLink_InEveryContainer_AreKept` (`PrintMark-MarkdownParser-LiteralBrackets`):
  the bracket is kept in a heading, table cells, a list item, a quotation, and a footnote, with emphasis and `<sup>`
  after it still read.
- `MarkdownParser_Brackets_BrokenLinkBesideLiteralBracket_IsStillDiagnosed`
  (`PrintMark-MarkdownParser-LiteralBrackets`): a link to a missing file beside an interval bracket is written as text
  with the report of its target, and never with `PM0007`.
- `MarkdownParser_Brackets_SpanBesideUnmatchedBracketAndLink_StillWorks` (`PrintMark-MarkdownParser-LiteralBrackets`): a
  span (`[text]{.class}`), an unmatched bracket, and a link in one paragraph are all read.
- `MarkdownParser_Parse_Wbr_IsABreakHintAndNotReported` (`PrintMark-MarkdownParser-WbrHint`): `<wbr>`, `<wbr/>`,
  `<wbr />`, `<WBR>`, and `<Wbr/>` in a paragraph become U+200B inside one text run and nothing is reported.
- `MarkdownParser_Parse_Wbr_WorksInEveryInlineContext` (`PrintMark-MarkdownParser-WbrHint`): the hint is in a heading, a
  pipe-table cell and the bold text inside it, a grid-table cell, emphasis, link text, and a Pandoc table cell, with no
  diagnostic.
- `MarkdownParser_Parse_Wbr_InCodeElementIsAHintAndInBackticksStaysLiteral` (`PrintMark-MarkdownParser-WbrHint`): the
  content of `<code>` and `<kbd>` holds the hint and `<wbr>` is not reported; a backtick code span keeps `<wbr>` and
  `&shy;` as typed with no diagnostic; the typed characters stay in a backtick span.
- `MarkdownParser_Parse_ClosingWbr_IsReportedAndDropped` (`PrintMark-MarkdownParser-WbrHint`): `</wbr>` is dropped and
  reported (`PM0004`) like any other tag without a meaning.
- `MarkdownParser_Parse_SoftHyphenEntity_BecomesTheCharacterAndAnchorIgnoresHints` (`PrintMark-MarkdownParser-WbrHint`):
  `&shy;`, `&#173;`, and `&#xAD;` become U+00AD, and the identifier of a heading with hints is the slug of its letters,
  while its title text has no hint character.
- `MarkdownParser_Parse_InlineHtmlBreak_IsAHardBreakInParagraphAndTableCell`: `<br>`, `<BR/>`, and `<br />` are hard
  breaks in a paragraph, and `first<br>second` in a table cell is text, a hard break, and text; each tag is reported.
- `MarkdownParser_Parse_UnknownInlineTag_StaysVisibleAndIsReported`: `<file>`, a tag with attributes, `<name>`,
  `<path>`, the HTML names `<input>` and `</output>`, and a custom element stay in the text as typed, and each tag gives
  one `PM0004` warning at its line.
- `MarkdownParser_Parse_UnknownInlineTag_InHeadingAndTableCell_StaysVisible`: the tag stays visible in a heading and in
  a table cell, and each is reported.
- `MarkdownParser_Parse_HtmlBlockWithQuotedGreaterThan_KeepsOnlyVisibleText`: a `>` inside a quoted attribute value
  (double or single quotes, also in a nested tag) does not end the tag, so only the visible text is kept, and a `>` in
  the text between tags is kept.
- `MarkdownParser_Parse_Footnote_BecomesReferenceWithNote`, `MarkdownParser_Parse_UnsupportedFootnoteForms_AreReported`,
  and `MarkdownParser_Parse_FootnoteWithUnsupportedBlock_KeepsTheTextAndReports`: a reference is an inline that carries
  the paragraphs of its definition and nothing is reported; an unused definition is `PM0005` on its own line and is left
  out, a reference inside a note is written as text and reported, and a heading in a note is a paragraph of its text,
  reported, while a list and code stay.
- `MarkdownParser_Parse_ExcessiveNesting_IsCutOffWithWarning`: nesting below and beyond the limit of Markdig is cut off
  with `PM0007` and still returns a document.
- `MarkdownParser_Parse_OddInput_NeverThrows`: control characters, unbalanced markup, unterminated fences, invalid
  entities, and a lone surrogate never throw.

#### Pandoc Extensions: Definition Lists, Task Lists, Scripts, and Captions

These scenarios are in `MarkdownParserSyntaxTests.cs`.

- `MarkdownParser_DefinitionList_TermsAndDefinitions_AreGroupedByTerm`,
  `MarkdownParser_DefinitionList_FormattedTermAndBlockContent_KeepsBoth`,
  `MarkdownParser_DefinitionList_TildeMarker_IsADefinition`, and
  `MarkdownParser_DefinitionList_InsideAListItem_IsNested` (`PrintMark-MarkdownParser-DefinitionLists`): terms with one
  or several definitions, several terms with shared definitions, a blank line between a term and its definition, a
  formatted term, a definition of several blocks, the tilde marker, and a list nested in a list item give the entries
  and blocks of the model and no diagnostic.
- `MarkdownParser_Caption_ColonOrTableLine_NextToATable_IsTheCaptionOfTheTable` (a theory of thirteen documents),
  `MarkdownParser_Caption_TwoCaptionedTables_EachKeepsItsCaption`,
  `MarkdownParser_Caption_ColonLineWithoutATable_IsADefinition`,
  `MarkdownParser_Caption_ColonLineDirectlyUnderText_BeforeATable_IsADefinition`, and
  `MarkdownParser_Caption_ColonLineGluedToAPipeTable_IsNotADefinitionOfTheTable`
  (`PrintMark-MarkdownParser-TableCaptionColon`): the caption of a pipe or a grid table is its caption after the table,
  and before it with nothing, a heading, a paragraph, or a list in front, with or without `{#tbl:id}`, in the colon form
  and the `Table:` form, over several lines, and for two tables in a row, and no definition list or stray paragraph is
  made of it; a colon line under a line of text stays a definition, also with a table after it, and a colon line with no
  table next to it is a definition.
- `MarkdownParser_TaskList_Boxes_AreTheStateOfTheItems` and
  `MarkdownParser_TaskList_NumberedListAndBoxInTheMiddle_AreRead` (`PrintMark-MarkdownParser-TaskLists`): `[ ]`, `[x]`,
  and `[X]` at the start of an item are the state of the item and not text, an ordinary item has none, and a box in the
  middle of an item is written as text.
- `MarkdownParser_Scripts_CaretAndTilde_MakeSuperscriptAndSubscript`,
  `MarkdownParser_Scripts_DoubleTilde_IsStillStrikethrough`,
  `MarkdownParser_Scripts_SingleTilde_IsNoLongerStrikethrough`, `MarkdownParser_Scripts_RunWithBlank_IsWrittenAsTyped`,
  `MarkdownParser_Scripts_EscapedBlank_BecomesANoBreakSpace`,
  `MarkdownParser_Scripts_FootnoteReferenceAndSuperscript_BothWork`, and
  `MarkdownParser_Scripts_InCellHeadingAndLink_AreRead` (`PrintMark-MarkdownParser-Scripts`): carets and a single tilde
  make superscripts and subscripts, two tildes stay strikethrough, a run with white space is written as typed, an
  escaped blank is a no-break space, a footnote reference still works beside a superscript, and scripts are read in
  cells, headings (whose identifier ignores the markers), and links.

The scenarios of footnotes are in `MarkdownParserTests.cs` and `MarkdownParserFootnoteTests.cs`:

- `MarkdownParser_Parse_FootnoteUsedTwice_GivesEachReferenceItsOwnNote`,
  `MarkdownParser_Footnote_AdjacentReferences_AreTwoReferences`,
  `MarkdownParser_Footnote_AdjacentBracketsThatAreNotReferences_KeepTheirMeaning`,
  `MarkdownParser_Footnote_DefinitionWithBlocks_KeepsEveryBlock`, and
  `MarkdownParser_Footnote_DefinitionsBelongToTheirFile` (`PrintMark-MarkdownParser-Footnotes`): a definition used twice
  is two references with equal content; two and three references side by side are all read, in order; two brackets that
  are not both references (undefined labels, a `[text][label]` link) keep the meaning that Markdown gives them; a
  definition holds a paragraph, a list, a quotation, and code in order; and a reference does not see a definition of
  another file, while the unused definition of that file is reported with its file and line.
- `MarkdownParser_InlineNote_Text_IsAReferenceWithItsFormattedParagraph`,
  `MarkdownParser_InlineNote_Brackets_NestAndAreEscaped`, `MarkdownParser_InlineNote_NotANote_IsTextOrSuperscript`, and
  `MarkdownParser_InlineNote_InBlocks_IsFoundEverywhere` (`PrintMark-MarkdownParser-InlineNotes`): an inline note is a
  reference with a paragraph that keeps emphasis and code; nested brackets, an escaped bracket, and a code span with a
  bracket give the whole text; a note that never closes is text and a superscript beside a note still works; and notes
  in a heading (whose identifier ignores them), a list item, a table cell, and across two lines are found.
- `MarkdownParser_InlineNote_NestedOrNotInline_IsReportedOrKeptAsText`
  (`PrintMark-MarkdownParser-UnsupportedFootnotes`): a note inside an inline note is written as text and reported on its
  line, and a text that is a list is the text of one paragraph.

The attribute block of a heading is in `Navigation/AnchorSlugAttributeTests.cs`:

- `MarkdownParser_Heading_AppendixClass_IsStrippedAndKept` and `Heading_Classes_AreCopiedAndEmptyByDefault`
  (`PrintMark-MarkdownParser-HeadingClasses`): `{.appendix}` and `{#id .appendix}` give the heading its classes, the
  text without the block, and the anchor of the text (or the identifier), only the level-1 heading with the class starts
  the appendices, a link to the title finds the heading, and the classes are a copy.
- `MarkdownParser_Heading_AppendixClassBelowLevelOne_IsReportedAndIgnored` (`PrintMark-MarkdownParser-HeadingClasses`):
  the class on a level-2 heading is one `PM0042` warning with the source and line, does not start the appendices, and is
  still taken from the text.

The numbered cross-references are in `MarkdownParserCrossReferenceTests.cs`:

- `MarkdownParser_CrossReference_BareForm_ReadsEachPrefix`,
  `MarkdownParser_CrossReference_CapitalizedPrefix_IsFlaggedAndOtherCapitalsAreText`,
  `MarkdownParser_CrossReference_BracketGroup_ReadsListsSuppressionCustomPrefixAndPage`, and
  `MarkdownParser_CrossReference_Name_TakesInnerPunctuationButNotTheEnd` (`PrintMark-MarkdownParser-CrossReferences`):
  each of the five prefixes is read with the text around it as text and a full stop after the name outside it; a capital
  first letter is flagged and `FIG` is text; a group has several references, the minus sign, a prefix of its own, and
  the suffix `, page`; a name keeps hyphens, underscores, dots, colons, and slashes inside and drops the punctuation at
  its end.
- `MarkdownParser_CrossReference_LookAlikes_StayLiteral` and
  `MarkdownParser_CrossReference_OtherConstructs_AreNotDisturbed` (`PrintMark-MarkdownParser-CrossReferences`): an
  e-mail address, a lone at sign, `@smith2020`, `[@smith2020]`, a prefix without a name, an escaped at sign, and an at
  sign after an underscore stay text exactly as typed; a reference in a code span is code, a link whose text holds a
  reference stays one link with the typed text, a reference link, two address links, and a footnote beside a reference
  are as before.
- `MarkdownParser_CrossReference_InBlocks_IsFoundEverywhere` (`PrintMark-MarkdownParser-CrossReferences`): a reference
  in a heading, a list item, emphasis, and a table cell is read.
- `MarkdownParser_CrossReference_Labels_AreCapturedFromCaptionsAttributesAndFences`
  (`PrintMark-MarkdownParser-CrossReferences`): the label of a table is read from a caption before and after it, of a
  figure from an image and a diagram, of a listing from its fence, a fence without one has none, and the heading's
  identifier is its anchor.

The brace form of diagram fences and the links to headings of other files are in `MarkdownParserBraceDiagramTests.cs`
and `Navigation/MarkdownParserDocumentWideLinkTests.cs`:

- `MarkdownParser_Parse_BraceDiagramFence_IsAFigure`, `MarkdownParser_Parse_BraceDiagramFence_EqualsThePlainForm`, and
  `MarkdownParser_Parse_BraceDiagramFence_ReadsTheLabel` (`PrintMark-MarkdownParser-BraceDiagrams`): every diagram
  language in the brace form (also in capitals, with no attribute, with a space or a class before, and `{ .mermaid }`)
  is a figure with the extension of its renderer, the source, the caption, and the size, equal to the plain form, and
  the label of the braces is the label of the figure, before or after the class.
- `MarkdownParser_Parse_PandocOnlyAttributes_AreInfoOnly` (`PrintMark-MarkdownParser-BraceDiagrams`): `imageClass` and
  `format` are one Info of the code PM0014 with the line and the two names, in both forms, and `caption`, `width`, and
  `background` (which is applied) are not named.
- `MarkdownParser_Parse_BraceFenceOfCode_StaysCode` and `MarkdownParser_Parse_DiagramInFootnote_IsPM0026`
  (`PrintMark-MarkdownParser-BraceDiagrams`): `{.cs}` is code with its language and no report; a diagram in a footnote
  is PM0026, a warning, and an error with the strict targets.
- `MarkdownParser_Parse_MathMlFence_IsAnEquationFigure`, `MarkdownParser_Parse_MathMlFence_ReadsTheAttributes`,
  `MarkdownParser_Parse_MathMlFence_CaptionIsTheAltAndExtraClassesAreIgnored`,
  `MarkdownParser_Parse_MathMlFence_UnknownAttribute_NamesTheEquation`, and
  `MarkdownParser_Parse_MathMlFence_EmptyAndNested` (`PrintMark-MarkdownParser-MathMlFences`): `mathml`, `MathML`,
  `mml`, and the brace classes (after other classes too) are a figure with the extension `.mml`, the text, and the
  default alt "MathML equation"; `caption`, `width`, `alt`, `#label`, and `display` are read and nothing is reported;
  the caption is the alt without `alt=`; an unknown attribute is PM0044 naming "a MathML equation"; an empty fence and a
  fence in a list item and a block quotation are figures.
- `MarkdownParser_Parse_AnchorOfOneOtherFile_ResolvesToThatHeading` and
  `MarkdownParser_Parse_CustomIdOfOtherFile_Resolves` (`PrintMark-MarkdownParser-DocumentWideLinks`): the heading of
  another file that comes before or after, by anchor, custom identifier, or automatic anchor, is the destination, with
  no report.
- `MarkdownParser_Parse_AnchorInOwnFile_WinsOverOtherFiles` and
  `MarkdownParser_Parse_LinkWithFileName_IsNotResolvedDocumentWide` (`PrintMark-MarkdownParser-DocumentWideLinks`): a
  heading of the file itself wins, and a link that names a file does not look in the others.
- `MarkdownParser_Parse_AnchorOfSeveralOtherFiles_IsReportedWithTheCandidates`,
  `MarkdownParser_Parse_AnchorOfNoFile_IsOnlyPM0028`, and
  `MarkdownParser_Parse_DocumentWideOff_AnchorOfOtherFileIsPM0028` (`PrintMark-MarkdownParser-DocumentWideLinks`): two
  other files with the anchor give no link, PM0028 and PM0043 (a warning, an error when strict) with the file and line
  and the names of the files; no file with the anchor gives only PM0028; with the setting off an anchor of another file
  is PM0028 only.
- `MarkdownParser_Parse_AnchorOfSeveralOtherFiles_NamesTheFirstInDocumentOrder`
  (`PrintMark-MarkdownParser-DocumentWideLinks`): with three other files that have the anchor, in an order that differs
  from the order of their names, the PM0043 message names all three and says that Pandoc would link to the first in
  document order.
- `MarkdownParser_Parse_AnchorOfSeveralOtherFiles_FirstAnchorSetting_ResolvesToTheFirst` and
  `MarkdownParser_Parse_FirstAnchorSetting_LeavesTheOtherRulesAlone` (`PrintMark-MarkdownParser-DocumentWideLinks`):
  with the setting the link goes to the first file in document order with no diagnostic, also in strict mode; a heading
  of the file itself still wins, one other file resolves as before, no file is PM0028, and the document-wide rule turned
  off wins over the setting.

#### TeX Math

These scenarios are in `MarkdownParserMathTests.cs` (`PrintMark-MarkdownParser-TexMath`, `-TexMathDisplayBlocks`,
`-TexMathPlaces`, `-TexMathPlainText`, `-TexMathLinear`, and `-TexMathOff`).

- `MarkdownParser_Math_AcceptedForms_AreReadWithTheirTex` (a theory): `$x$`, an equation with underscores and a star
  (`$a_b*c$`, not emphasis), a fraction, an escaped dollar sign inside math, a text over two lines, `$$x$$`, display
  math with blanks and with line breaks, and `$$a$b$$` are read with the TeX trimmed, inline or display as written, and
  the document reports that it has math.
- `MarkdownParser_Math_RejectedForms_AreText` (a theory): a space after the opening or before the closing sign, prices
  such as `costs $5 and $6` and `$20,000 and $30,000`, a sign without a partner, a digit after the closing sign, an
  unmatched `$$`, an escaped dollar sign, a code span, and a lone `$` are text, and the document has no math.
- `MarkdownParser_Math_InCode_IsNeverMath`: a dollar sign inside a fenced code block, an indented code block, and a
  code span is code, and the document has no math.
- `MarkdownParser_Math_AmongText_KeepsTheTextAroundIt`: math among text, emphasis, and strong text is read in each, with
  the text around it kept, and a sentence may end with it.
- `MarkdownParser_Math_DisplayLabel_IsReadFromTheAttributeBlock` and
  `MarkdownParser_Math_DisplayWithOtherAttributes_HasNoLabel` (theories): `{#eq:energy}` after blanks, with the marks
  that a name may hold, and with no blank, is the label of the block; no attribute block is no label; `{#fig:a}`,
  `{#eq:}`, `{#eq:a .big}`, `{.big}`, and an unclosed block are not labels and stay text after the equation.
- `MarkdownParser_Math_DisplayInParagraph_SplitsTheParagraph` and
  `MarkdownParser_Math_TwoDisplays_AreTwoBlocksWithTheirLines`: a paragraph with a display equation is the text before
  it, the equation block, and the text after it, with no empty paragraph made of the blanks and breaks around it, and
  two display equations are two blocks with their labels and their own lines.
- `MarkdownParser_Math_InContainers_IsReadWhereverTextIs`: math is read in list items, quotations, headings, table
  cells, footnotes, and link text.
- `MarkdownParser_Math_InCaptionsTermsAndDefinitions_IsRead`: math is read in the caption of a table, the caption of a
  figure, a definition term, and a definition, and a `$$d$$` equation in a table cell and in a heading stays an inline
  equation with the display flag set (there is no block to split).
- `MarkdownParser_Math_InHeading_AnchorFollowsTheTypedText`: the text of a heading is the math as typed and its
  identifier is made from that text.
- `MarkdownParser_Math_Off_LeavesDollarSignsAsText`: with math off the dollar signs are plain text, also in a footnote,
  the document has no math, and nothing is reported.
- `MarkdownParser_Math_HostileText_IsLinear`: a text of twenty thousand unmatched dollar signs, one of twenty thousand
  escaped dollar signs, and one of twenty thousand braces is read in a time that does not grow with the square of its
  length, and never throws.
- `TexMathSyntax_TryRead_EdgeCases_FollowTheRules`: the syntax function gives the TeX, the mode, the label, and the end
  for the edge cases of the rules (the closing sign decides, an escape skips the next character, the end of the text
  ends the search).

#### Typed sources and included files

The tests are in `MarkdownParserIncludeTests.cs` and `LineSpecTests.cs`; they parse text with files held in memory
(`MemoryResources` through an `IncludeReader`), with no file system.

- `MarkdownParser_Parse_TypedSources_AreOneBlockAndNothingIsParsedAsMarkdown` (`PrintMark-MarkdownParser-TypedSources`):
  a Markdown source, a source whose listing starts with `---` and has a line that starts with `#`, and a picture source
  give one heading, one code block (with the caption, label, and language of the content), and one figure (with the
  alternative text, caption, and label), in order, with no front matter and no diagnostic.
- `MarkdownParser_Parse_IncludeFence_IsAListingOfTheFileRelativeToTheMarkdown`
  (`PrintMark-MarkdownParser-IncludeFence`): a fence with `include` between two paragraphs is one code block of the file
  with the fence's language, the name of the source and the line of the fence, and the line endings made line feeds.
- `MarkdownParser_Parse_IncludeFence_ReadsTheOptionsOfTheFence`: the lines, caption, label, line numbers, and highlight
  of the plain form, of the Pandoc form with a class, and of a fence with no language (the language of the extension).
- `MarkdownParser_Parse_IncludeFence_StartNumbersTheLines`: `start` numbers the lines that are shown.
- `MarkdownParser_Parse_IncludeFence_PathStartsAtTheFolderOfTheMarkdown`: a path with `..` from a Markdown file in a
  deep folder, and a path from a Markdown file at the root.
- `MarkdownParser_Parse_IncludeFence_NeverParsesTheFileAndNeverRecurses`: an included Markdown file with a heading and a
  fence that includes another file is shown as text: no heading, the inner fence not followed.
- `MarkdownParser_Parse_IncludeFence_InsideContainersAndOnDiagramFences_IsAListing`: a fence in a list item, and a fence
  that names `mermaid` with `include`, are code blocks and no figure.
- `MarkdownParser_Parse_IncludeFenceWithBody_IsReportedAndTheBodyIsIgnored`
  (`PrintMark-MarkdownParser-IncludeFenceProblems`): a body gives one `PM0053` at the line of the fence, and the file is
  shown.
- `MarkdownParser_Parse_IncludeFenceThatCannotBeRead_IsReportedAndLeftOut`: a missing file, an empty `include`, and a
  parse with no reader are `PM0053` warnings with the block left out, and an error when the targets are strict.
- `MarkdownParser_Parse_IncludeFenceWithBadLines_IsReportedAndShowsWhatExists`: a range that runs backwards, a range
  that runs past the end, and a range that chooses no line.
- `MarkdownParser_Parse_IncludeFenceWithUnknownLanguage_IsReportedAndPlainFencesAreUnchanged`: `klingon` is reported and
  the lines are shown, `text` is not reported, and a fence of an unknown language with no `include` is not reported.

#### Cancellation (`MarkdownParserCancellationTests.cs`)

- `MarkdownParser_Parse_CancelledToken_ThrowsWhereALiveTokenParses`
  (`PrintMark-MarkdownParser-Cancellation-BeforeEachSource`): a token that is cancelled before the call ends it with an
  `OperationCanceledException` where a live token returns the document.
- `MarkdownParser_Parse_CancelledAtThePerSourceCheck_ParsesNoFurtherSourceAndReadsNoInclude`
  (`PrintMark-MarkdownParser-Cancellation-BeforeEachSource`): three sources that each include a file; the token is live
  when the call starts, and an internal seam (the `checkpoint` parameter of `Parse`, a `null` in every real call)
  cancels it when the check before the parse of the second source is reached. A parse with no cancellation reaches that
  check three times, once for each source; the cancelled one stops at the second, reaches no other checkpoint (the log
  of checkpoints is two entries), and asks the resolver for no include file, so only that check can have stopped it: the
  loops that follow have their own checks, which the seam does not cancel at, and the test fails without it.
- `MarkdownParser_Parse_CancelledWhileReadingAnInclude_StopsBeforeTheNextSource`
  (`PrintMark-MarkdownParser-Cancellation-BeforeEachConversion`): two sources that each include a file; a resolver
  cancels the token when the first file is opened, so the parse ends before the second source: the second file is never
  asked for, while a live token reads both.

- `PrintMarkCompiler_Compile_IncludedFileThatIsNotUtf8_IsReportedAtTheFenceAndNamesTheFile` and
  `MarkdownParser_Parse_IncludeFence_ConvertsUtf16AndEscalatesABadFileInStrictMode`
  (`PrintMark-MarkdownParser-IncludeText`): the included file of the issue (UTF-8 then UTF-16LE) is a `PM0055` warning
  at the Markdown file and the line of the fence that names the included file, its own line, and the byte offset, and an
  error when the targets are strict; an included UTF-16LE file with a mark is shown correctly with the note `PM0056` at
  the fence. The tests are in `PrintMarkCompilerTextEncodingTests.cs`; the details are in the *Compiler Verification*
  document.
