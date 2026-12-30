## DocumentModel Verification

This document describes the unit-level verification strategy for the `DocumentModel` unit.

### Verification Approach

The unit is verified by unit tests in `DocumentModelTests.cs` and `LineSpecTests.cs`. The model types are plain
immutable records, so the tests construct them directly and assert on what a consumer can observe: the values read back,
the plain text of inlines, the behavior of a derived copy, and the copying of lists (including the highlight ranges of
the code options and the blocks of an admonition). Nothing is mocked; the unit has no dependencies other than the .NET
base class library (and the `Length` value of the Theme unit, which tests build directly).

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory objects.

### Acceptance Criteria

All scenarios below pass on every target framework. Any wrong value read back, any original changed by a derived copy,
or any list that changes after the producer changed its own is a failure.

### Test Scenarios

#### Blocks

- `DocumentModel_Document_Construction_ExposesSourceNamesAndBlocksInOrder`: a document returns its source names and
  blocks in the order supplied.
- `DocumentModel_Block_AllKinds_CarrySourceNameAndLine`: every block kind, including the table, the figure, and the
  admonition, reports its source name and line.
- `DocumentModel_Block_AllKinds_ExposeTheirContent`: heading level, identifier, and content; paragraph inline content;
  list order, start number, looseness, and items; the blocks of a list item and of a quotation; code text and language.
- `DocumentModel_Block_Attributes_DefaultIsEmpty`: a block starts with an empty attribute bag.
- `DocumentModel_ListAndHeading_PandocStyleDefaultsAndVariants`: a list is decimal with a period and a heading is
  numbered and listed by default; a derived list holds a roman numbering with parentheses and a start of 4, and a
  derived heading is neither numbered nor listed.
- `DocumentModel_PageBreak_IsABlockWithSourceAndLine`: a page break is a block with its source name and line, and equal
  to another page break with the same values.
- `DocumentModel_Block_WithExpression_LeavesOriginalUnchanged`: a derived copy changes, the original does not.
- `DocumentModel_Collections_AreCopiedWhenCreatedOrDerived`: after the producer adds to or clears its own lists, the
  document, a paragraph, and an emphasis still hold what they were given, a derived copy holds the list that was set
  (also after that list is cleared), and a null list is rejected.
- `DocumentModel_Block_Attributes_AreCopiedWhenSet`: changing the producer's dictionary afterwards does not change the
  block's attributes.
- `DocumentModel_Table_ExposesColumnsRowsSpansAndCaptionAndCopiesLists`: the alignment and relative width of columns,
  the header and body rows, a cell that spans two columns, the caption, and that clearing the producer's lists changes
  nothing.
- `DocumentModel_Figure_FileAndInlineDiagram_ExposePictureAltCaptionAndFallback`: a figure of a file (path, kind, title,
  requested width, no fallback) and of an inline diagram (text, kind, fallback code block), with the alternative text
  and a caption that is copied.
- `DocumentModel_CodeOptionsAndAdmonition_ExposeTheirValues`: the options of a code block (size, numbering, first line,
  highlighted ranges, wrapping, caption), no options by default, and the kind, title, and blocks of an admonition.
- `DocumentModel_CodeOptionsAndAdmonition_Collections_AreCopiedWhenCreatedOrDerived`: after the producer adds to its own
  highlight list or block list, the code options and the admonition still hold what they were given; a variant derived
  with `with` holds the list that was set (also after that list is cleared); a null list is rejected with an
  `ArgumentNullException`.
- `DocumentModel_HeadingAndLink_AnchorAndDestination_AreExposedAndOptional`: a heading made without an anchor has none,
  a derived heading carries an anchor and destination, and a link carries a destination instead of an address.

#### Inlines

- `DocumentModel_Inline_TextAndCode_PlainTextIsOwnText`: text and code spans return their text.
- `DocumentModel_Inline_FormattingAndLinks_PlainTextIgnoresFormatting`: nested formatting and a link flatten to words.
- `DocumentModel_Inline_Link_ExposesUriAndContent`: a link exposes its address and its text content.
- `DocumentModel_Span_ExposesClassAndContentAndPlainTextIsContent` (`PrintMark-DocumentModel-Span`): a span exposes its
  class and content, copies the list it was given (a later change is not seen), has the plain text of its content also
  inside strong text and through `ToPlainText`, and a derived span has the new content.
- `DocumentModel_InlineImage_ExposesPictureAndAltAndPlainTextIsAlt` (`PrintMark-DocumentModel-InlineImage`): an inline
  image exposes its picture reference and alternative text, and its plain text is the alternative text (nothing for a
  decorative picture), also through `ToPlainText`.
- `DocumentModel_Inline_Breaks_PlainTextIsSingleSpace`: soft and hard breaks flatten to one space.
- `DocumentModel_InlineText_ToPlainText_Null_ThrowsArgumentNullException`: null content is rejected.
- `DocumentModel_DefinitionList_CopiesItsListsAndScriptsReadAsText` (`PrintMark-DocumentModel-DefinitionLists`): a
  definition list, its items, terms, and definitions copy the lists they are given (a later change by the producer is
  not seen) and reject null, a superscript and a subscript read as the text of their content, and a list item has no
  task state unless one is given.
- `DocumentModel_FootnoteRef_CopiesItsBlocksAndReadsAsNoText` (`PrintMark-DocumentModel-Footnotes`): a footnote
  reference keeps its label and a copy of its blocks (a later change by the producer is not seen), reads as no text
  inside a sentence, derives a variant with other blocks, and rejects null.
- `CrossReference_Items_AreCopiedAndCompareByValue` (`PrintMark-DocumentModel-CrossReference`): a numbered
  cross-reference copies its references (a later change by the producer is not seen), reads as the text that was typed,
  and a reference compares by value.
- `DocumentModel_InlineMath_CarriesTexSourceLabelAndLine` and
  `DocumentModel_MathBlock_IsABlockWithTexSourceLineAndLabel` (`PrintMark-DocumentModel-Math`): inline math keeps its
  TeX, mode, source text (its plain text), label and line, a display equation is a block with its TeX, source, line and
  label (or none), and equal equations compare equal.
- `MarkdownParser_Math_AcceptedForms_AreReadWithTheirTex`,
  `MarkdownParser_Math_DisplayLabel_IsReadFromTheAttributeBlock`, and
  `MarkdownParser_Math_TwoDisplays_AreTwoBlocksWithTheirLines` (`PrintMark-DocumentModel-Math`, in
  `MarkdownParserMathTests.cs`, which builds the model through the parser, as the cross-reference scenarios do): an
  inline equation exposes its TeX and its mode, a display equation is a block with its TeX, its label (or none), and its
  line and source name, and the source of an inline equation is the math as typed.
- `DocumentModel_InlineText_ContainsMath_FindsMathAtAnyDepthAndKeepsThePlainText` (`PrintMark-DocumentModel-Math`):
  content holds math when an equation is inside emphasis, strong text, strike-through, a superscript, a subscript, a
  span, or a link (also inside two of them), and does not hold math for text, code, or a link that spells `$x$` as text
  or code; empty content has none; the plain text of text and a link with an equation is `a $x$` (the math as typed);
  and a null list throws `ArgumentNullException`.
- `DocumentModel_Heading_TitleStyle_IsAbsentByDefaultAndKeptWhenSet` (`PrintMark-DocumentModel-HeadingTitleStyle`): a
  heading has no title style unless one is set, a heading with one keeps its level and the name through a copy with
  another change, and differs from a heading without it.

#### Line ranges

The tests are in `LineSpecTests.cs` and use only text.

- `LineSpec_TryParse_WellFormedText_GivesRangesInOrderWritten` and
  `LineSpec_TryParse_MalformedText_IsRefusedWithMessage` (`PrintMark-DocumentModel-LineRanges`): ranges with white space
  are read in the order written, and fifteen kinds of malformed text (empty, a double comma, zero, signs, backwards,
  open, three numbers, words, a semicolon, a space, and a number over the integer range) are refused with a message that
  shows the accepted form and the text.
- `LineSpec_Select_NoRanges_ChoosesTheWholeFile`, `LineSpec_Select_Ranges_ChoosesLinesInFileOrderOnce`,
  `LineSpec_Select_RangePastTheEnd_IsCutAndReported`, and `LineSpec_Select_NoLineChosen_ShowsTheWholeFileAndReports`: no
  range shows the whole file, overlapping ranges written out of order give the lines once in file order, a range past
  the end is cut with a message, and ranges that choose no line (also in an empty file) show the whole file with a
  message.
