### LineBreaker Verification

This document describes the unit-level verification strategy for the `LineBreaker` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/LineBreakerTests.cs`. The fonts of the font packages are a documented
dependency of the unit (it measures with them) and are used for real; the tests compute expected widths with the same
face, so the assertions state facts about widths ("no line is wider than the width", "the next word would not have
fitted") instead of magic numbers. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A line wider than the width (other than a single character), a lost,
reordered, or duplicated character, a line that could have taken the next word, a wrong merge of styles, a justified
line that does not fill the width, a justified line that should not be stretched, a lost break opportunity at a hyphen
across styled pieces, or a lost blank line between trailing forced breaks is a failure. For small capitals a lower case
letter that is not a capital at the small size, another character that is not at the full size, a piece that carries the
flag, a surrogate pair that is cut, a word of pieces that a line breaks inside (other than the characters of a word
wider than the line), a hyphen that is not a break opportunity after a letter of small capitals, a width that is not the
sum of the widths of the pieces at their own sizes, two runs that differ in their small capitals that are merged, and a
style without small capitals that is changed are failures too (`PrintMark-LineBreaker-SmallCaps`).

#### Test Scenarios

- `LineBreaker_Break_ShortText_ReturnsOneLineWithAllText`: text that fits is one line of the measured width.
- `LineBreaker_Break_LongText_BreaksAtSpacesAndEveryLineFits`: lines fit, have no spaces at the ends, and join to the
  original text.
- `LineBreaker_Break_LongText_FillsEachLineGreedily`: the first word of the next line would not fit on the line before.
- `LineBreaker_Break_WhitespaceRuns_CollapseToOneSpaceAndEndsAreTrimmed`: spaces, tabs, and carriage returns, also
  across item boundaries, give single spaces and trimmed ends.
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
- `LineBreaker_Break_LineFeedInText_IsForcedBreak` and
  `LineBreaker_Break_LineFeedAtEndAndConsecutive_NoEmptyLineAtEndBlankLinesBetween`: a line feed inside a text ends the
  line like a forced break (the white space around it is dropped and the lines are not justified), also across items;
  one at the end leaves no empty line and consecutive ones leave blank lines.
- `LineBreaker_Break_InlineImageItem_IsUnbreakableAndMeasured` (`PrintMark-LineBreaker-InlineMathNarrowest`, with the
  scenario below): an inline picture is a word of its own width that moves
  to the next line when it does not fit, keeps its picture in a segment of its own, and counts in the natural widths.
- `LineBreaker_NaturalWidthsWithBreaks_InlinePicture_CanBeScaledDownToHalfInTheHardMinimum`
  (`PrintMark-LineBreaker-InlineMathNarrowest`): a picture of 80 points between two words has the narrowest width 80 and
  the hard minimum 40 (half of it, because the layout scales a picture that is wider than its column), and the widest
  width holds the picture and the first word.
- `LineBreaker_Break_InlinePictureWithDescent_KeepsTheDescentOnTheSegment` (`PrintMark-LineBreaker-InlineMathDescent`):
  a line of text with a picture that hangs 4 points below the baseline and one that has no depth keeps the same
  `InlinePicture` object on each segment, the depths are 4 and 0 and the heights above the baseline are 9 for both, so
  that the layout can grow the row of the line for what hangs below the text.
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
- `LineBreaker_SmallCapsSplit_LowerCaseOnly_BecomesSmallCapitalsAndTheRestKeepsItsSize`
  (`PrintMark-LineBreaker-SmallCaps`): "Pear tree 42, ß!" in small capitals is the pieces "P", "EAR", " ", "TREE", and
  " 42, ß!" (the capitals at 80% of 11 points, the rest at 11), no piece carries the flag, a size of 60% gives 6.6
  points, and a text of capitals and digits is one piece at the full size.
- `LineBreaker_SmallCapsSplit_FlagOffOrEmptyText_ReturnsTheInput` (`PrintMark-LineBreaker-SmallCaps`): a style without
  the flag gives the text and the same style as one piece (whatever its small capitals size), an empty text gives no
  piece, the defaults of a run style are no small capitals and 0.8, and a null text or style is rejected.
- `LineBreaker_SmallCapsSplit_CapitalTheFaceCannotShowAndSurrogatePairs_StayWholeAndFullSize`
  (`PrintMark-LineBreaker-SmallCaps`): a letter whose capital the bundled face lacks (U+0250) keeps its form and size
  while the letter after it becomes a capital, and a cased letter and an emoji outside the basic plane (surrogate pairs)
  stay whole at the full size between small capitals, with every character of the text kept.
- `LineBreaker_SmallCapsSplit_TitleCaseLetter_StaysWholeAndFullSize` (`PrintMark-LineBreaker-SmallCaps`): the title case
  letter U+01C5, whose invariant upper case U+01C4 differs and which the face can show but which is not a lower case
  letter, stays whole at the full size between the lower case letters "a" and "b", which become the capitals "A" and "B"
  at the small size.
- `LineBreaker_Break_SmallCapsHyphenAndDashState_ArePerCharacterAcrossPieces` (`PrintMark-LineBreaker-SmallCaps`):
  "well-known" in a width that holds "KNOWN" but not both parts breaks after the hyphen into "WELL-" (pieces "WELL" at
  8.8 and "-" at 11 points) and "KNOWN" with the measured widths, a dash that starts the second of two items still
  follows the letter that ended the first, the whole word fits on one line in a wide line, and a minus before a digit is
  not a break.
- `LineBreaker_Break_SmallCapsWord_IsOneChunkAndNeverExceedsTheWidth` (`PrintMark-LineBreaker-SmallCaps`): 30 words in
  150 points break at spaces only, in order and in capitals, no line is wider than 150 and each is as wide as its
  pieces, the first word of the next line would not have fitted, a line of two words is "ALPHA", a space at the full
  size, and "BRAVO" with the measured width, and a word of 20 letters in 40 points is cut between characters into parts
  that fit.
- `LineBreaker_NaturalWidths_SmallCaps_EqualTheWidthsOfBreak` (`PrintMark-LineBreaker-SmallCaps`): the widest width of
  three words is the width of the line that `Break` makes of them, the narrowest is the widest word, and for
  "well-known" the widest is the whole word and the narrowest the longer part.
- `LineBreaker_Break_RunsThatDifferInSmallCaps_DoNotMergeAndDefaultStyleIsUnchanged`
  (`PrintMark-LineBreaker-SmallCaps`): a plain run and a run of capitals give two segments in their styles with the
  measured width, capitals of two sizes give two segments and of one size one, and a run without small capitals is one
  segment of its own style as wide as the font says.
- `LineBreaker_Break_RaisedRun_IsASegmentOfItsOwnAndKeepsItsWidth` (`PrintMark-LineBreaker-Rise`): a raised run is never
  merged with plain text of the same face, two runs with the same rise are one segment, and the rise does not change the
  measured width.
- `LineBreaker_FindSoftBreaks_Words_BreakAtNaturalPoints` (`PrintMark-LineBreaker-BreakTokens`): sixteen words give
  their break offsets: after an underscore, dot, slash, backslash, hyphen, and colon (once for a run of them, as in
  `https://`), at `aB` and before the last capital of `HTTPServer`, none for a plain or all-capital word, a word that
  ends in the punctuation, a single letter, a base letter with a combining mark, or a surrogate pair.
- `LineBreaker_Break_TokenWiderThanALine_BreaksAtNaturalPointsAndKeepsFragments` and
  `LineBreaker_Break_TokenThatFitsALine_MovesWholeToTheNextLine` (`PrintMark-LineBreaker-BreakTokensWhole`): a token of
  59 characters in a line that holds its first piece fills each line with as many pieces as fit, no line is wider than
  the width or has a space or a hyphen, the lines join to the token, each ends after an underscore or before a capital,
  each is one merged segment, and the segments are fragments of the token that start with the first and end with the
  last; a token that fits a line moves whole to the next line with no fragment.
- `LineBreaker_Break_PieceWiderThanALine_BreaksAnywhere` and `LineBreaker_Break_FlagOff_BreaksBetweenCharactersAsBefore`
  (`PrintMark-LineBreaker-BreakTokensOff`): forty capitals in a line of twelve, and a token whose first piece is too
  wide, break between characters with no line wider than the width and every character kept; without the flag the first
  line of the same token ends in the middle of a piece, as before, with no fragment.
- `LineBreaker_Break_TokenInTwoStyles_KeepsOneTokenAcrossSegments` (`PrintMark-LineBreaker-BreakTokensMarked`): a token
  in a plain and a bold run is one token for the fragments, with one first and one last.
- `LineBreaker_NaturalWidthsWithBreaks_Token_HardMinimumIsTheWidestPiece`
  (`PrintMark-LineBreaker-BreakTokensNarrowest`): the hard minimum is the widest piece between natural points, the
  narrowest is the width of the token and the widest the same, they equal those of the text without the flag (whose hard
  minimum is the narrowest), a word without points has the same two, and input without text gives zeros.
- `LineBreaker_Break_HyphenInsideAWord_MarksThatTheWordContinues` (`PrintMark-LineBreaker-BreakTokensMarked`): a line
  that ends at a hyphen inside a word of text with the flag says that the word goes on; a hyphen followed by a space, a
  forced break, and text without the flag do not.
