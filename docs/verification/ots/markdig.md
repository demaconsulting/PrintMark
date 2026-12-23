## Markdig Verification

This document provides the verification evidence for the Markdig runtime OTS software item. Requirements for this OTS
item are defined in the Markdig OTS Software Requirements document (`docs/reqstream/ots/markdig.yaml`).

### Verification Approach

Markdig is verified by integration tests in `test/OtsSoftwareTests/MarkdigTests.cs` that call Markdig directly, not
through the library, with the same pipeline configuration the library builds (CommonMark plus strikethrough, auto links,
pipe tables, grid tables, footnotes, custom containers, and YAML front matter). Each test parses a small Markdown text
and asserts on the typed syntax tree: the kinds of blocks and inlines, the properties PrintMark reads (levels, delimiter
characters and counts, addresses, list properties, footnote labels, line numbers), and the exception that Markdig raises
for excessive nesting. Vendor evidence is not used because the properties under test are those of the extension
configuration of this repository.

### Test Environment

No setup beyond the standard test runner; the tests use only in-memory strings and run on every target framework.

### Acceptance Criteria

All scenarios below pass on every target framework. A construct that is not recognized as the expected kind of syntax
node, a property with a wrong value, or an exception that is not thrown for the nesting scenario is a failure.

### Test Scenarios

- `Markdig_Parse_CommonMarkBlocks_ProducesTypedSyntaxTree` (`PrintMark-OTS-Markdig-CommonMark`): headings in both styles
  with levels, a paragraph, a bullet list holding a numbered list, a quotation, fenced code with its info string,
  indented code, and a thematic break.
- `Markdig_Parse_Lists_ReportLooseAndStartNumber` (`PrintMark-OTS-Markdig-Lists`): a tight list and a loose numbered
  list that starts at 7.
- `Markdig_Parse_CommonMarkInlines_ProducesTypedInlines` (`PrintMark-OTS-Markdig-Inlines`): emphasis and strong
  emphasis (delimiter character and count), a code span, a link and an image with their addresses.
- `Markdig_Parse_WrappedLine_ProducesSoftBreak` and `Markdig_Parse_TrailingSpacesAndBackslash_ProduceHardBreaks`
  (`PrintMark-OTS-Markdig-LineBreaks`): a wrapped line gives a soft break and no hard break; two trailing spaces and a
  trailing backslash each give a hard break.
- `Markdig_Parse_CharacterEntities_ProduceEntityInlineWithCharacter` (`PrintMark-OTS-Markdig-Entities`): a named and a
  numeric entity carry the original text and the character they stand for.
- `Markdig_Parse_InlineHtml_ProducesHtmlInlinesWithTag` (`PrintMark-OTS-Markdig-InlineHtml`): the opening and the
  closing tag of an element are HTML inlines that name the tag.
- `Markdig_Parse_Strikethrough_ProducesTildeEmphasis` (`PrintMark-OTS-Markdig-Strikethrough`): double tildes give an
  emphasis run with delimiter count 2; single tildes stay plain text.
- `Markdig_Parse_AutoLinks_RecognizesBareWebAddresses` (`PrintMark-OTS-Markdig-AutoLinks`): a bare address with a
  scheme and one starting with `www.` are links.
- `Markdig_Parse_AngleAutolinks_RecognizesWebAndMailAddresses` (`PrintMark-OTS-Markdig-AngleAutolinks`): an
  angle-bracket web address and a mail address are autolinks, and only the mail address is flagged as e-mail.
- `Markdig_Parse_PipeTables_ProducesRowsAndCells` (`PrintMark-OTS-Markdig-PipeTables`): a table with a header row and a
  body row of two cells each.
- `Markdig_Parse_PipeTableSeparator_GivesAlignmentAndRelativeWidths` (`PrintMark-OTS-Markdig-PipeTables`): the left,
  center, and right alignment of three columns, and widths of 12.5, 6.25, and 81.25 percent for separators of 2, 1, and
  13 dashes (the ratio of the dash counts, summing to 100).
- `Markdig_Parse_PipeTableEqualSeparators_GivesEqualWidths` (`PrintMark-OTS-Markdig-PipeTables`): three columns with
  separators of equal length each get a third of the width.
- `Markdig_Parse_GridTables_ProducesRowsAndCells` (`PrintMark-OTS-Markdig-GridTables`): a grid table whose double line
  marks the header row, with two cells in each row.
- `Markdig_Parse_CustomContainers_ProducesContainerWithInfoAndChildren` (`PrintMark-OTS-Markdig-CustomContainers`): a
  `::: warning` container with the info `warning` and one paragraph.
- `Markdig_Parse_Footnotes_ProducesReferenceAndDefinition` (`PrintMark-OTS-Markdig-Footnotes`): a reference and a
  definition in a footnote group, the definition carrying its label (with the leading caret) and the reference linked
  to that definition.
- `Markdig_Parse_YamlFrontMatter_ProducesFrontMatterBlock` (`PrintMark-OTS-Markdig-FrontMatter`): front matter as the
  first block.
- `Markdig_Parse_SourcePositions_ReportZeroBasedLines` (`PrintMark-OTS-Markdig-SourcePositions`): lines of a paragraph
  and a heading.
- `Markdig_Parse_SourcePositionsOfNestedAndExtensionBlocks_ReportZeroBasedLines`
  (`PrintMark-OTS-Markdig-SourcePositions`): lines of front matter, a list and its item, a block quote nested in the
  item, fenced code, a table and both its rows, a custom container and the paragraph in it, an HTML block, and a
  thematic break.
- `Markdig_Parse_HtmlBlocks_ReportKindIncludingComments` (`PrintMark-OTS-Markdig-HtmlBlocks`): a comment block and
  another HTML block are told apart.
- `Markdig_Parse_ExcessiveNesting_ThrowsArgumentException` (`PrintMark-OTS-Markdig-NestingLimit`): thousands of nested
  quotation levels raise an `ArgumentException`.
- `Markdig_Parse_NestingAtTheBoundary_ParsesJustBelowAndRefusesAtTheLimit` (`PrintMark-OTS-Markdig-NestingLimit`): 127
  nested quotation levels (just below the limit) are parsed with every level kept, and 128 levels raise an
  `ArgumentException`. The boundary is the behavior of Markdig 1.8.0, the version that the library pins.
- `Markdig_Parse_DefinitionLists_ProducesItemsWithTermsAndDefinitions` (`PrintMark-OTS-Markdig-DefinitionLists`): a term
  with two colon lines and a term with a definition after a blank line give one list of three items, the first with the
  term and a definition paragraph, the second with a definition only, and the third with its term.
- `Markdig_Parse_DefinitionLists_ColonLineAfterPipeTable_SwallowsTheTable` (`PrintMark-OTS-Markdig-DefinitionLists`):
  the vendor behavior that PrintMark parses colon captions itself: with the extension alone, a colon line after a pipe
  table makes a definition list and no table.
- `Markdig_Parse_TaskLists_ProducesBoxInlineWithState` (`PrintMark-OTS-Markdig-TaskLists`): `[ ]` and `[x]` at the start
  of an item are box inlines with the state, and an item without a box has none.
- `Markdig_Parse_SuperscriptAndSubscript_ProduceSingleDelimiterEmphasis` and
  `Markdig_Parse_Strikethrough_ProducesTildeEmphasis` (`PrintMark-OTS-Markdig-SuperSubscript`): a caret run and a single
  tilde run are emphasis runs of one delimiter, a run with a blank in it is reported as a run too, and two tildes are
  still the strikethrough run.
- `Markdig_Parse_FootnoteDefinition_HoldsSeveralBlocksAndABackLink` and
  `Markdig_Parse_FootnoteWithoutReference_IsOnlyAmongTheLinkReferenceDefinitions`
  (`PrintMark-OTS-Markdig-FootnoteDefinitions`): a definition of two paragraphs and a list keeps them as its children
  and has an arrow back to the reference, and a definition that nothing refers to is not in the footnote group but is
  among the link reference definitions of the document, without a link, while the used one has its link.
- `Markdig_Parse_AdjacentFootnoteReferences_AreReadAsOneReferenceLink` (`PrintMark-OTS-Markdig-FootnoteAdjacency`): the
  vendor behavior that PrintMark closes itself: two references side by side are one reference to the second.
- `Markdig_Parse_InlineNote_IsNotRecognized` (`PrintMark-OTS-Markdig-InlineNoteGap`): the vendor gap that PrintMark
  closes itself: `^[text]` is text, with no footnote link and no group.
