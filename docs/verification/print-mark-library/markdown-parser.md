## MarkdownParser Verification

This document describes the unit-level verification strategy for the `MarkdownParser` unit.

### Verification Approach

The unit is verified by unit tests in `MarkdownParserTests.cs` that call `MarkdownParser.Parse` with Markdown text and
assert on the returned document model and diagnostics. Nothing is mocked: the unit has no injectable dependencies, and
Markdig (the runtime OTS item it uses) is exercised for real, because the behavior under test is the conversion of
Markdig's real syntax tree. Tests build the model expectations with the model types of the `DocumentModel` unit, which
is a documented dependency. Markdig itself is verified separately in `OtsSoftwareTests` (see *Markdig Verification*).

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

### Acceptance Criteria

All scenarios below pass on every target framework. Each scenario asserts the model (kinds, text, levels, lines, source
names) and the diagnostics (code, severity, source name, line) exactly, so a wrong construct, a lost word, a wrong line,
or a missing or extra diagnostic is a failure.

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
- `MarkdownParser_Parse_MultipleSources_DiagnosticsNameTheirSource`: a warning names the source and line that caused it.
- `MarkdownParser_Parse_InlineDiagnostics_NameTheLineOfTheConstruct`: constructs on the second and third line of one
  paragraph, in a quotation, and in a list item are reported at their own lines (image, inline HTML, link target, and
  footnote reference), not at the line where the block starts.

#### Blocks

- `MarkdownParser_Parse_AtxHeadings_ReturnsLevelsOneToSix` and
  `MarkdownParser_Parse_SetextHeadings_ReturnsLevelsOneAndTwo`: both heading styles with their levels and text.
- `MarkdownParser_Parse_HeadingIds_AreSlugsMadeUnique` and
  `MarkdownParser_Parse_HeadingIds_PunctuationOnlyHeadingsAreUnique`: punctuation, repeated headings, repeated hyphens,
  and headings without letters or digits (including an empty heading and a heading named `Heading`, across two sources),
  all with distinct, non-empty identifiers.
- `MarkdownParser_Parse_BulletList_ReturnsTightBulletedList`,
  `MarkdownParser_Parse_OrderedList_KeepsStartNumberAndLooseness`, and
  `MarkdownParser_Parse_NestedList_IsContainedInItem`: lists, start numbers, looseness, and nesting.
- `MarkdownParser_Parse_BlockQuote_ContainsNestedBlocks`: a quotation holding a paragraph and a list.
- `MarkdownParser_Parse_FencedCode_KeepsTextAndLanguage`,
  `MarkdownParser_Parse_FencedCodeWithAttributes_KeepsOnlyFirstWordAsLanguage`,
  `MarkdownParser_Parse_IndentedAndPlainFencedCode_HaveNoLanguage`, and
  `MarkdownParser_Parse_CodeWithWindowsLineEndings_NormalizesToLineFeeds`: code text, the language as the first word of
  the info string (attributes ignored), and line endings.
- `MarkdownParser_Parse_ThematicBreak_ReturnsBreakBetweenParagraphs`: a rule between two paragraphs.

#### Inlines and Links

- `MarkdownParser_Parse_InlineFormatting_MapsToModelKinds` and `MarkdownParser_Parse_NestedEmphasis_KeepsNesting`:
  emphasis, strong, strikethrough, code spans, and nesting.
- `MarkdownParser_Parse_LineBreaks_DistinguishSoftAndHard`: wrapped lines, two-space breaks, and backslash breaks.
- `MarkdownParser_Parse_EscapesAndEntities_AreResolvedIntoOneTextRun`: escapes and entities merge into one text run.
- `MarkdownParser_Parse_AbsoluteLinks_BecomeLinksWithNormalizedAddresses`,
  `MarkdownParser_Parse_LinkWithoutText_ShowsAddress`, and
  `MarkdownParser_Parse_ReferenceLink_ResolvesDefinitionAndHidesIt`: links, autolinks, bare addresses, mail addresses,
  empty link text, and reference definitions.
- `MarkdownParser_Parse_RelativeAndAnchorLinks_BecomeTextWithWarnings`,
  `MarkdownParser_Parse_UnsafeScheme_BecomesTextWithWarning`, and
  `MarkdownParser_Parse_UnsupportedLinkWithoutText_ShowsTargetAsText`: other targets become text with `PM0006` on the
  right line, and the target itself when the link has no text.

#### Unsupported Constructs and Robustness

- `MarkdownParser_Parse_Table_BecomesRowParagraphsWithWarning`: row paragraphs, bold header, one `PM0001` on the table
  line.
- `MarkdownParser_Parse_Image_BecomesAltTextWithWarning`: alternative text or placeholder, `PM0002`.
- `MarkdownParser_Parse_HtmlBlock_KeepsTextWithWarning`, `MarkdownParser_Parse_HtmlComment_IsDroppedWithoutWarning`,
  `MarkdownParser_Parse_InlineHtmlComment_IsDroppedWithoutWarning`, and
  `MarkdownParser_Parse_InlineHtml_DropsTagsKeepsTextWithWarnings`: HTML text kept, block and inline comments silent,
  `PM0003` and `PM0004` (two for a tag pair, none for a comment next to a tag).
- `MarkdownParser_Parse_Footnote_BecomesTextWithWarnings`: reference and definition as text, `PM0005`.
- `MarkdownParser_Parse_ExcessiveNesting_IsCutOffWithWarning`: nesting below and beyond the limit of Markdig is cut off
  with `PM0007` and still returns a document.
- `MarkdownParser_Parse_OddInput_NeverThrows`: control characters, unbalanced markup, unterminated fences, invalid
  entities, and a lone surrogate never throw.
