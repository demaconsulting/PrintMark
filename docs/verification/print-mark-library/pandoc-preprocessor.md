## PandocPreprocessor Verification

This document describes the unit-level verification strategy for the `PandocPreprocessor` unit.

### Verification Approach

The unit is verified by unit tests in `PandocPreprocessorTests.cs` that call `PandocPreprocessor.Run` with short
Markdown texts and assert on the rewritten text and the table of list styles that it returns, and
`PandocPreprocessor.TryReadRoman` with letters. The unit is a pure function of its input with no dependencies other than
the two enumerations of the list style (of the DocumentModel unit, which the tests use directly), so nothing is mocked.
The conversion of the rewritten text into lists is verified in the MarkdownParser unit, and the printed markers in the
BlockLayouter unit and the system scenarios.

### Test Environment

No setup beyond the standard test runner: the tests use only in-memory strings.

### Acceptance Criteria

All scenarios below pass on every target framework. A marker that is not rewritten, a line of text that is rewritten, a
style, start, or delimiter that differs from the first item of the list, a rewritten text whose length, lines, or
columns differ from the input, a list inside code, front matter, or a comment that is rewritten, an ordinary list that
is touched, or a different result for the same input is a failure.

### Test Scenarios

#### Markers and Styles

- `PandocPreprocessor_Run_FancyListMarkers_AreRewrittenToSameWidthDigits`: six lists of different styles that follow
  each other are rewritten to digits of the same width, the text keeps its length and its lines, and lists that follow
  each other get alternating delimiters.
- `PandocPreprocessor_Run_Marker_StyleStartAndDelimiter` (a theory over 14 markers): the numbering, the delimiter, and
  the start value of the list on line 1 for letters, roman numerals, numbers in parentheses, and the automatic number,
  in both cases.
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
- `PandocPreprocessor_Run_UpperCaseLetterWithOneSpace_IsNotAList`: `B. Russell` is text and `B.  Russell` is a list.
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
