### LineBreaker Verification

This document describes the unit-level verification strategy for the `LineBreaker` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/LineBreakerTests.cs`. The bundled fonts are a documented dependency of the
unit (it measures with them) and are used for real; the tests compute expected widths with the same face, so the
assertions state facts about widths ("no line is wider than the width", "the next word would not have fitted") instead
of magic numbers. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A line wider than the width (other than a single character), a lost,
reordered, or duplicated character, a line that could have taken the next word, a wrong merge of styles, a justified
line that does not fill the width, a justified line that should not be stretched, a lost break opportunity at a hyphen
across styled pieces, or a lost blank line between trailing forced breaks is a failure.

#### Test Scenarios

- `LineBreaker_Break_ShortText_ReturnsOneLineWithAllText`: text that fits is one line of the measured width.
- `LineBreaker_Break_LongText_BreaksAtSpacesAndEveryLineFits`: lines fit, have no spaces at the ends, and join to the
  original text.
- `LineBreaker_Break_LongText_FillsEachLineGreedily`: the first word of the next line would not fit on the line before.
- `LineBreaker_Break_WhitespaceRuns_CollapseToOneSpaceAndEndsAreTrimmed`: spaces, tabs, and line feeds, also across item
  boundaries, give single spaces and trimmed ends.
- `LineBreaker_Break_NonBreakingSpace_KeepsWordsTogether`: a pair joined by a non-breaking space moves to the next line
  as a unit.
- `LineBreaker_Break_NonBreakingSpaceInOversizedWord_SplitsToFitWidth`: a joined group wider than a line is split to
  fit, losing nothing (the width limit takes precedence).
- `LineBreaker_Break_HyphenInsideWord_AllowsBreakAfterHyphen`: a compound word breaks after its hyphen.
- `LineBreaker_Break_ZeroWidthSpace_AllowsBreakAndIsNotDrawn`: a zero-width space is a break opportunity that leaves no
  trace in the text or the width.
- `LineBreaker_Break_HyphenAtStartOfStyledItem_AllowsBreakAfterHyphen`: a hyphen that starts an item of another style
  still follows the letter before it and is a break opportunity.
- `LineBreaker_Break_HyphenAfterSpaceOrForcedBreakAcrossItems_DoesNotCreateBreakOpportunity`: a hyphen that follows a
  space or a forced break at an item boundary stays with the next character.
- `LineBreaker_Break_LeadingHyphen_DoesNotCreateBreakOpportunity`: a hyphen after a space stays with the next character.
- `LineBreaker_Break_StyledRuns_KeepStylesAndMergeNeighbors`: styles are kept per segment and equal neighbors merge.
- `LineBreaker_Break_WordAcrossStyles_IsNotSplitBetweenStyles`: a word of two styles moves as a whole.
- `LineBreaker_Break_AdjacentDifferentLinks_StaySeparateSegments`: runs of different links never merge; runs of one link
  do.
- `LineBreaker_Break_ForcedBreak_EndsLineAndIsNotJustified`: a forced break ends the line, and neither line is
  justified.
- `LineBreaker_Break_ConsecutiveAndTrailingForcedBreaks_KeepBlankLineButNoTrailingLine`: two breaks between texts leave
  a blank line; a trailing break leaves none, and n trailing breaks leave n - 1 blank lines.
- `LineBreaker_Break_NoText_ReturnsNoLines`: nothing, only white space, and only a forced break give no lines.
- `LineBreaker_Break_WordWiderThanLine_SplitsBetweenCharactersAndEveryLineFits`: a very long word is split, fits, and
  loses nothing.
- `LineBreaker_Break_LongWordAfterShortWord_StartsOnNewLine`: the long word starts a new line after the short word.
- `LineBreaker_Break_WidthSmallerThanCharacter_PlacesOneCharacterPerLine`: a width of one point gives one character per
  line.
- `LineBreaker_Break_Justify_FullLinesFillWidthAndLastLineIsNot`: justified lines are exactly as wide as the width
  except the last.
- `LineBreaker_Break_NoJustifyOrNoSpaces_AddsNoExtraSpace`: no extra space without the option or without spaces.
- `LineBreaker_Break_NullItems_ThrowsArgumentNullException`: a null item list is rejected.
- `LineBreaker_WrapPreformatted_ShortText_KeepsSpacesExactly`: leading, inner, and trailing spaces survive.
- `LineBreaker_WrapPreformatted_EmptyText_ReturnsOneEmptyLine`: empty text is one empty line.
- `LineBreaker_WrapPreformatted_LongText_CutsBetweenCharactersAndKeepsEverything`: a long line is cut into lines that
  fit (never clipped) and all characters are kept.
- `LineBreaker_WrapPreformatted_NullArguments_ThrowArgumentNullException`: null text and null style are rejected.
- `LineBreaker_Break_ZeroWidthSpace_AllowsBreakAndIsNotDrawn`: a long identifier with zero-width spaces breaks at them
  and the lines contain no zero-width space.
- `LineBreaker_NaturalWidths_ChunksAndForcedBreaks_GiveNarrowestAndWidest`: the narrowest width is that of the widest
  word, the widest is that of the longest line between forced breaks, and input without text gives zero for both.
- `LineBreaker_WrapStyled_LongLine_KeepsEveryCharacterAndBreaksAfterSpaces`: a long highlighted line keeps every
  character, breaks after spaces, makes continuation lines narrower by the indent, is kept whole when wrapping is off,
  and a line without spaces is cut between characters.
- `LineBreaker_Break_RunsWithDifferentTransform_AreNotMerged`: two neighboring runs with the same transform give one
  segment, and runs with an uppercase and no transform give two segments that keep their styles.
- `LineBreaker_Break_LetterSpacing_AddsToWordsSpacesAndWrapsEarlier` (`PrintMark-LineBreaker-LetterSpacingWidths`): a
  line of three words with 0.8 points is the width of the text in the face plus 0.8 for each of its 19 characters
  (spaces included, the segment widths add up), and 40 words in 200 points need more lines with spacing than without, no
  line wider than 200, and the same words.
- `LineBreaker_Break_LetterSpacing_LongWordSplitAndNegativeSpacing_UseTheSameWidths`: a word wider than the line is
  split between characters with the spacing of each character in the width of every part, a negative spacing narrows the
  text, and a character with a surrogate pair counts once.
- `LineBreaker_NaturalWidths_LetterSpacing_IncludesTheSpacing`: the narrowest width is the widest word and the widest
  width the longest line, each with the spacing of its characters.
- `LineBreaker_Break_LetterSpacing_JustifiesToTheWidthAndDoesNotMergeDifferentSpacing`: every line but the last of
  justified spaced text fills the width, two neighboring runs with the same spacing give one segment, and runs with
  0.8 points and none give two segments, each as wide as its own text.
