## PandocPreprocessor Verification

This document describes the unit-level verification strategy for the `PandocPreprocessor` unit.

### Verification Approach

The unit is verified by unit tests in `PandocPreprocessorTests.cs` and `PandocPreprocessorTableTests.cs` that call
`PandocPreprocessor.Run` with short Markdown texts and assert on the rewritten text, the table of list styles, the
tables, and the problems that it returns, and `PandocPreprocessor.TryReadRoman` and `TryReadTablePlaceholder` with
letters and text. The unit is a pure function of its input with no dependencies other than
the two enumerations of the list style and the column alignment (of the DocumentModel unit, which the tests use
directly), so nothing is mocked.
The conversion of the rewritten text into lists and tables is verified in the MarkdownParser unit, and the printed
markers and tables in the BlockLayouter unit and the system scenarios.

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

### Acceptance Criteria

All scenarios below pass on every target framework. A marker that is not rewritten, a line of text that is rewritten, a
paragraph that starts with a marker that could start a sentence and is rewritten without a second item of the next
value, a list that is not rewritten with its second item, kept back work of a list that was never confirmed that is
done, a style, start, or delimiter that differs from the first item of the list, a rewritten text whose length, lines,
or columns differ from the input, a list inside code, front matter, or a comment that is rewritten, an ordinary list
that is touched, a table that is cut at another column than the middle of the gap, with another alignment or width than
the rules give, or that moves a later line, a rule or a heading underline that is taken for a table or reported, a
table-like text that is replaced or not reported, or a different result for the same input is a failure.

### Test Scenarios

#### Markers and Styles

- `PandocPreprocessor_Run_FancyListMarkers_AreRewrittenToSameWidthDigits`: six lists of different styles (each of two
  items, because a marker that could start a sentence needs a second item) that follow each other are rewritten to
  digits of the same width, the text keeps its length and its lines, and lists that follow each other get alternating
  delimiters.
- `PandocPreprocessor_Run_Marker_StyleStartAndDelimiter` (a theory over 14 markers): the numbering, the delimiter, and
  the start value of the list on line 1 for letters, roman numerals, numbers in parentheses (each with a second item
  with the next value), and the automatic number (alone), in both cases.
- `PandocPreprocessor_Run_LoneI_IsRoman_LoneCIsAlpha`: a lone `i` starts a roman list and takes `ii` and `v`, a lone
  `c` starts an alphabetic list, and an alphabetic list takes `i` as a letter.
- `PandocPreprocessor_Run_HashAfterPlainItem_ContinuesTheList`: the automatic number continues an ordinary numbered list
  and records no style.
- `PandocPreprocessor_Run_DifferentMarkerKind_StartsAnotherList`: another family after a blank line starts a list with
  its own style.
- `PandocPreprocessor_TryReadRoman_Letters_ValueOrNothing` (a theory): numerals in either case give their values, and
  forms such as `iiii` and `vx`, other letters, and the empty text give nothing.

#### Rules

- `PandocPreprocessor_Run_FirstItemWithoutBlankLine_IsNotAList`: markers straight after a line of text are left alone.
- `PandocPreprocessor_Run_UpperCaseLetterWithOneSpace_IsNotAList`: `B. Russell` is text, `B.  Russell` alone is text
  too, and the same with a second item is a list.
- `PandocPreprocessor_Run_SolitaryMarkerParagraph_IsNeverAList` (a theory over ten sentences that start with `(a)`,
  `(1)`, `a)`, `A.`, `i.`, `I.`, `(i)`, `(iv)`, and the initials `J.  Smith` and `J. Smith`): at the start of the
  text, after a blank line, straight under a heading, and between two paragraphs the text comes back as the same string
  with no style, no table, and no problem.
- `PandocPreprocessor_Run_SolitaryAutomaticMarker_IsAList`: the automatic number `#.` is a list on its own.
- `PandocPreprocessor_Run_SecondItemWithTheNextValue_MakesAList`: `(a)` with lines of its own, `(b)` and, after a blank
  line, `(c)` are one list, and all three markers are rewritten.
- `PandocPreprocessor_Run_SecondMarkerThatIsNotTheNextItem_IsNotAList` (a theory): `(a)` then `(c)`, `(a)` then `a)`,
  `(a)` then `(1)`, `(a)` then an indented `(b)`, and `i.` then `j.` leave the text unchanged with no style and no
  problem.
- `PandocPreprocessor_Run_ListInsideATentativeItem_FollowsTheList`: a list of two inside an item that is only a
  sentence stays text, and the same list is rewritten once the list around it has a second item.
- `PandocPreprocessor_Run_LooksLikeMarkerButIsNot_IsUntouched` (a theory): `e.g.`, `i.e.`, a word in parentheses, no
  white space after the marker, a letter and a period inside a word, zero, a sentence, and a hash tag are left alone.
- `PandocPreprocessor_Run_NestedFancyList_UnderListItem_IsRecognized`: a lettered list directly under a bullet item and
  a list inside an item after a blank line, indented four columns, are rewritten with their own lines recorded.

#### Regions and Invariants

- `PandocPreprocessor_Run_IndentedCode_FenceFrontMatterAndComment_AreNotTouched`: markers in front matter, in fences of
  backticks and tildes, in an HTML comment, and in indented code leave the text unchanged (the same string).
- `PandocPreprocessor_Run_AfterFenceAndComment_ListIsRecognized`: a list after a fence and a comment is rewritten and
  the markers inside the fence are not.
- `PandocPreprocessor_Run_BlockQuote_IsNotTouched`: markers in a block quotation are left alone.
- `PandocPreprocessor_Run_PlainDecimalLists_AreUntouched`: ordinary lists with both delimiters, bullets, and text with
  periods and parentheses leave the text unchanged.
- `PandocPreprocessor_Run_LineAndColumnCounts_AreUnchanged`: a text with Windows line breaks and tabs keeps its length
  and the positions of every line break and tab, and the lists are recorded on the right lines.
- `PandocPreprocessor_Run_NullAndEmpty_ThrowAndPassThrough`: a null text is rejected and an empty text comes back empty.
- `PandocPreprocessor_Run_SameInput_SameOutput`: two runs over the same text give the same text and styles.

#### Tables

- `PandocPreprocessor_Run_SimpleTableWithHeader_ColumnsAlignmentsAndRows`: a simple table after a paragraph gives its
  header and two rows, the line of the first row, no multiline flag, and a text in which the lines of the table are the
  placeholder (at the indent of the header) and empty lines.
- `PandocPreprocessor_Run_AlignmentFromHeaderPosition_AllFour`: header text flush right, flush left, flush with both
  ends, and centered over the dashes gives right, left, default, and center.
- `PandocPreprocessor_Run_HeaderlessTable_UsesFirstRowForAlignment`: a table that starts with dash groups and ends with
  a closing line has no header, and its first row (flush left, centered, flush right) decides the alignment.
- `PandocPreprocessor_Run_MultilineTable_JoinsLinesAndKeepsRelativeWidths`: a multiline table with a header joins the
  lines of a cell with a space, separates rows at blank lines, and gives the widths 4/22 and 18/22 from its dashes.
- `PandocPreprocessor_Run_MultilineTableWithoutHeader`: a multiline table without a header has rows that span lines.
- The continuation of a row in a multiline table with a header and no blank line in its body
  (`PrintMark-PandocPreprocessor-TableContinuation`):
  `PandocPreprocessor_Run_MultilineTableWithoutBlankLines_ContinuationLineJoinsTheCell` (the report of the issue: a last
  cell that wraps over two lines is one cell of one row, with the same header, widths, row lines, and line count),
  `..._SeveralContinuationLinesAndEmptyCells` (four lines of a cell, cells that continue on different lines, an empty
  cell), `..._AlignmentAndHeaderLinesAreUnchanged` (the header decides the alignment and joins its lines),
  `..._EmptyFirstColumnOnTheFirstLineIsARow` (no row above to continue), `..._FirstColumnTextStartsARow`,
  `PandocPreprocessor_Run_MultilineTableWithBlankLines_RowsAreUnchanged` (the blank lines decide, even for a row that
  starts with an empty first column),
  `PandocPreprocessor_Run_HeaderlessAndSimpleTables_EveryLineIsARowEvenWithAnEmptyFirstColumn`, and
  `..._IsDeterministic`.
- `PandocPreprocessor_Run_EmptyCell_IsEmpty_AndLastColumnLongerThanDashes_IsKept`: a missing cell is empty and the text
  of the last column past its dashes is kept.
- `PandocPreprocessor_Run_SingleDashGroupAndRules_AreNotATable` (a theory over six texts): the underline of a heading, a
  line of single dashes, and lines of dashes between paragraphs are not tables and are not reported.
- `PandocPreprocessor_Run_TableInsideFenceOrIndentedCode_IsUntouched`: a table in front matter, in fences, in a comment,
  and in indented code leaves the text unchanged.
- `PandocPreprocessor_Run_TableInsideListItem_IsRecognized`: a table indented by the text of a list item is found and
  keeps its indent.
- `PandocPreprocessor_Run_LineNumbersAfterTable_Unchanged` (a theory over three line breaks): the text has as many lines
  as before and the paragraph after the table is on its old line.
- `PandocPreprocessor_Run_TableLikeTextWithoutForm_IsReportedAndLeftAlone` (a theory over five texts): a header without
  a row, a top line that is not closed, a multiline table without its closing line, a word across a column boundary, and
  dashes without rows are left unchanged and reported with their first line.
- `PandocPreprocessor_Run_TwoTables_GetTheirOwnPlaceholders`: two tables are numbered in source order.
- `PandocPreprocessor_Run_TableWithoutBlankLineBefore_IsNotRecognized`: a table straight after a line of text is not
  one.
- `PandocPreprocessor_Run_TabInRow_IsExpandedToTabStops`: a tab in a row counts as the tab stop it moves to.
- `PandocPreprocessor_Run_Tables_SameInput_SameOutput`: two runs over the same text give the same text and tables.
- `PandocPreprocessor_TryReadTablePlaceholder_OnlyThePlaceholderForm` (a theory): only the marks, the name, and a number
  are a placeholder.
