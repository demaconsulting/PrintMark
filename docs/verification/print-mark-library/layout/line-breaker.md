### LineBreaker Verification

This document describes the unit-level verification strategy for the `LineBreaker` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/LineBreakerTests.cs`, `Layout/LineBreakerTokenTests.cs` (long tokens), and
`Layout/LineBreakerLadderTests.cs` (the break ladder). The fonts of the font packages are a documented
dependency of the unit (it measures with them) and are used for real; the tests compute expected widths with the same
face, so the assertions state facts about widths ("no line is wider than the width", "the next word would not have
fitted") instead of magic numbers. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A line wider than the width (other than a single character), a lost,
reordered, or duplicated character, a line that could have taken the next word, a wrong merge of styles, a justified
line that does not fill the width, a justified line that should not be stretched, a lost break opportunity at a hyphen
across styled pieces in a token longer than 20 characters, or a lost blank line between trailing forced breaks is a
failure. A short token (20 characters or fewer, such as `REQ-001`, `SYS_REQ-001`, or `well-known`) that is broken at any
separator (a hyphen, underscore, dot, slash, backslash, colon, or camelCase boundary) when it fits a line, a short ID
that is broken between characters while its pieces at its natural points fit a line, a hyphen that is separated from the
digit after it at the natural points, a token of 21 characters that is not a long token, a width of the ladder that is
wider than the one before it, a floor that is not the widest single character, a word that descends further than it
needs, a lost or clipped character at any width, and a break-tokens switch that does not decide the hyphens of a long
token (with the standard UAX #14 wrap after a hyphen kept when it is off, never before a digit) are failures too
(`PrintMark-LineBreaker-ShortTokensWhole`, `PrintMark-LineBreaker-ShortTokensEverySeparator`,
`PrintMark-LineBreaker-BreakTokensOffHyphen`, `PrintMark-LineBreaker-TokenTiers`, `PrintMark-LineBreaker-BreakLadder`,
`PrintMark-LineBreaker-HyphenBeforeDigit`, `PrintMark-LineBreaker-GlyphFloor`). For small capitals a lower case letter
that is not a capital at the small size, another character that is not at the full size, a piece that carries the flag,
a surrogate pair that is cut, a word of pieces that a line breaks inside (other than the characters of a word wider than
the line), a hyphen that is not a break opportunity after a letter of small capitals, a width that is not the sum of the
widths of the pieces at their own sizes, two runs that differ in their small capitals that are merged, and a style
without small capitals that is changed are failures too (`PrintMark-LineBreaker-SmallCaps`). A hint that is not a break
opportunity in any style, one that is drawn, a soft hyphen that draws a hyphen where no line breaks or a hyphen in
another font or size than its run, a line that is wider than the width because of a hyphen, a hyphen or a hint character
that reaches the extracted text, a token that a hint broke without the whole token in its fragments, a natural point
used before a hint when the pieces between hints fit a line, and a hint width that is not the widest piece between hints
(with the hyphen of a soft hyphen) are failures too (`PrintMark-LineBreaker-ZeroWidthBreaks`,
`PrintMark-LineBreaker-SoftHyphen`, `PrintMark-LineBreaker-HintOrder`, `PrintMark-LineBreaker-HintMinimum`).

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
- `LineBreaker_Break_HyphenInsideLongWord_AllowsBreakAfterHyphen` (`PrintMark-LineBreaker-HyphenBreaks`): a compound
  word of 25 characters breaks after its hyphen in a width that holds its first part. The earlier scenario for the
  10-character word "well-known" is replaced by the next one, because a short word is no longer broken at its hyphen.
- `LineBreaker_Break_ShortHyphenatedToken_IsNeverBrokenAtTheHyphen` (`PrintMark-LineBreaker-ShortTokensWhole`):
  `REQ-001` between words moves whole to its own line; in a width that holds only `REQ-` it is split between characters
  (the pieces join to `REQ-001` and fit), not at the hyphen; "well-known" stays whole.
- `LineBreaker_Break_TokenLengthBoundary_KeepsShortTokensWholeAndBreaksLongOnes`
  (`PrintMark-LineBreaker-ShortTokensWhole`): tokens of 19, 20, 21, and 22 characters in a width one point below the
  token: 19 and 20 stay whole (the first line is not the part before the hyphen), 21 and 22 break after the hyphen.
- `LineBreaker_Break_BreakTokensTrue_HyphenatedTokenMovesWholeUntilWiderThanALine`
  (`PrintMark-LineBreaker-BreakTokensOffHyphen`): a 30-character token with hyphens of a style that breaks tokens moves
  whole to the next line when it fits a line, breaks after the hyphens when it is wider than a line, and the same token
  of a style that does not break tokens wraps after its hyphens.
- `LineBreaker_Break_ShortTokenAcrossStyles_StaysWhole` (`PrintMark-LineBreaker-ShortTokensWhole`): `REQ-` plain and
  `001` bold are one token: one line, two segments, and the whole ID moves to the next line.
- `LineBreaker_Break_ShortIdExactlyTheWidthOrOneCharacterWider_StaysWholeOrBreaks`
  (`PrintMark-LineBreaker-ShortTokensWhole`): a width exactly that of `REQ-001` keeps it whole under both values of the
  flag; one character narrower, the style that breaks tokens breaks after the hyphen and the other between characters,
  with no line wider than the width.
- `LineBreaker_Break_ShortTokenWiderThanALine_BreaksAtTheHyphenWhenTokensBreak`
  (`PrintMark-LineBreaker-ShortTokensWhole`): `REQ-001` of a style that breaks tokens in a width that holds `REQ-` gives
  `REQ-` and `001`, each a fragment of `REQ-001`.
- `LineBreaker_Break_TrailingHyphenBeforeSpace_KeepsTheWordAndTheSpaceBreak` (`PrintMark-LineBreaker-ShortTokensWhole`):
  "pre- and post-war" breaks at the space, a hyphen before a space stays with its word, and "post-war" stays whole.
- `LineBreaker_Break_ZeroWidthSpace_AllowsBreakAndIsNotDrawn`: a zero-width space is a break opportunity that leaves no
  trace in the text or the width.
- `LineBreaker_Break_HyphenAtStartOfStyledItem_AllowsBreakAfterHyphen`: a hyphen that starts an item of another style
  still follows the letter before it and is a break opportunity (checked with a bold "straightforward" and a plain
  "-wellknown": 25 characters in all, so the token is long).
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
- `LineBreaker_NaturalWidthsLadder_InlinePicture_CanBeScaledDownToHalfInTheNaturalWidth`
  (`PrintMark-LineBreaker-InlineMathNarrowest`): a picture of 80 points between two words has the whole width 80 and
  the natural width 40 (half of it, because the layout scales a picture that is wider than its column), and the widest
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
  "straightforward-wellknown" (25 characters) in a width that holds "STRAIGHTFORWARD-" but not both parts breaks after
  the hyphen into "STRAIGHTFORWARD-" (pieces "STRAIGHTFORWARD" at 8.8 and "-" at 11 points) and "WELLKNOWN" with the
  measured widths, a dash that starts the second of two items still follows the letter that ended the first, the whole
  word fits on one line in a wide line, the short word "well-known" stays whole in a line that holds it, and a minus
  before a digit is not a break.
- `LineBreaker_Break_SmallCapsWord_IsOneChunkAndNeverExceedsTheWidth` (`PrintMark-LineBreaker-SmallCaps`): 30 words in
  150 points break at spaces only, in order and in capitals, no line is wider than 150 and each is as wide as its
  pieces, the first word of the next line would not have fitted, a line of two words is "ALPHA", a space at the full
  size, and "BRAVO" with the measured width, and a word of 20 letters in 40 points is cut between characters into parts
  that fit.
- `LineBreaker_NaturalWidths_SmallCaps_EqualTheWidthsOfBreak` (`PrintMark-LineBreaker-SmallCaps`): the widest width of
  three words is the width of the line that `Break` makes of them, the narrowest is the widest word, for
  "straightforward-wellknown" the widest is the whole word and the narrowest the longer part, and for the short word
  "well-known" the narrowest is the whole word.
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
- `LineBreaker_NaturalWidthsLadder_Token_NaturalIsTheWidestPiece`
  (`PrintMark-LineBreaker-BreakTokensNarrowest`): the natural width is the widest piece between natural points, the
  whole width is the width of the token and the widest the same, they equal those of the text without the flag (whose
  natural width is the whole width), a word without points has the same two, and input without text gives all zeros.
- `LineBreaker_Break_HyphenInsideAWord_MarksThatTheWordContinues` (`PrintMark-LineBreaker-BreakTokensMarked`): a line
  that ends at a hyphen inside a word of text with the flag says that the word goes on; a hyphen followed by a space, a
  forced break, and text without the flag do not.
- `LineBreaker_NaturalWidthsLadder_ShortHyphenatedId_StaysWholeUntilTheHyphenRung`,
  `LineBreaker_NaturalWidthsLadder_LongTokenAndShortId_ShrinkInTiers`,
  `LineBreaker_NaturalWidthsLadder_TokenLengthBoundary_IsTwentyCharacters`, and
  `LineBreaker_NaturalWidthsLadder_EmptyInputAndPicture_AreZeroAndScalable` (`PrintMark-LineBreaker-TokenTiers`):
  `REQ-001` has the whole ID as its whole, hint, and natural width, the longer of `REQ-` and `001` as its hyphen width,
  and its widest glyph as its floor (for text without the flag the first four are all the whole ID); a 59-character test
  name has the widest piece between natural points as its natural and hyphen width; a cell with both has the larger of
  each; a token of 20 characters has a natural width equal to its whole width, whether its separator is a hyphen or an
  underscore, and a lower hyphen width, one of 21 characters a lower natural width; input without text gives zeros, and
  a picture counts at half its width at every rung below the whole width.
- `LineBreaker_Break_ShortTokenAtEverySeparator_StaysWholeWithRoom` (`PrintMark-LineBreaker-ShortTokensEverySeparator`):
  `SYS_REQ-001`, `pump_driver`, `pump.driver`, `src/main`, `dir\file`, `key:value`, `camelCaseId`, and a token of 20
  characters stay one whole piece of text without a fragment in a line that holds them, alone and moved to the next
  line behind a word.
- `LineBreaker_Break_ShortTokenWiderThanALine_BreaksAtEveryNaturalPointBeforeCharacters`
  (`PrintMark-LineBreaker-ShortTokensEverySeparator`): in a line that holds the widest piece and a little more, the
  same six tokens break exactly at their natural points (`SYS_|REQ-|001`, `pump.|driver`, `src/|main`, `dir\|file`,
  `key:|value`, `camel|Case|Id`), each line a fragment of the whole token, and no line is wider than the width;
  `LineBreaker_Break_ShortTokenPiecesStillTooWide_FallBetweenCharacters`: in a line narrower than `SYS_` the pieces
  break between characters, nothing is lost; `LineBreaker_Break_ShortTokenHyphenBeforeDigit_IsOnlyARungFourPoint`:
  `SYS_REQ-001` in a line that holds `SYS_REQ-` gives `SYS_REQ-` and `001`.
- `LineBreaker_Break_LongTokenWithUnderscore_StillBreaksAtRungThree`
  (`PrintMark-LineBreaker-ShortTokensEverySeparator`): `Configuration_Manager` (21 characters) breaks at its underscore
  in a line that holds `Configuration_`, while `Configuration_Manage` (20 characters) stays whole in a line that holds
  it.
- `LineBreaker_NaturalWidthsLadder_ShortTokenAtEverySeparator_IsWholeUntilTheHyphenRung` and
  `LineBreaker_NaturalWidthsLadder_ShortAndLongTokenInOneCell_FollowTheirOwnRung`
  (`PrintMark-LineBreaker-ShortTokensEverySeparator`, `PrintMark-LineBreaker-TokenTiers`): for each of the six
  separators a short token has equal whole, hint, and natural widths and the widest of its pieces as its hyphen width
  (the floor below it), a long token of the same shape has a natural width below its whole width and the same hyphen
  width, a style without the flag has no rung 3 and 4; in one cell the natural width is the larger of the whole short
  token and the widest piece of the long one, the hyphen width the larger of the pieces of both.
- `LineBreaker_NaturalWidthsLadder_IdColumnAndLongNameColumn_FollowTheirOwnRung` (`PrintMark-LineBreaker-TokenTiers`): a
  column of IDs has equal whole and natural widths and a lower hyphen width, a long test name has a natural width below
  its whole width and no hyphen width of its own, and the hyphen before a digit in a long token is a rung 4 point (the
  natural width is the whole token, the hyphen width the longer of the two parts).
- `LineBreaker_NaturalWidthsLadder_AnyText_IsMonotoneAndTheFloorIsTheWidestElement` (`PrintMark-LineBreaker-TokenTiers`,
  `PrintMark-LineBreaker-GlyphFloor`): for seven kinds of text (an ID, words, a test name, a URL, a code with a hyphen
  before a digit, one letter, nothing) and four styles (breaking, letter spacing, small capitals, not breaking) every
  width is never above the one before it, and the floor is the widest single character, letter spacing included.
- `LineBreaker_NaturalWidthsLadder_TokenOverTheLimit_CountsItsWidestStretchAtRungOne`
  (`PrintMark-LineBreaker-WholeTokenLimit`): a 70-character token with an underscore after every eight letters keeps its
  whole width, a 71-character one counts at its widest stretch between natural points (its natural width, below its
  full width, which stays its widest width), a 200-character hash is unchanged, and the pair that the signatory block
  reads (`NaturalWidths`, or the ladder with `capWholeTokens: false`) still measures the long token whole.
- `LineBreaker_FindSoftBreaks_HyphenBeforeDigit_IsNoNaturalPoint` (`PrintMark-LineBreaker-HyphenBeforeDigit`): no
  natural point is between a hyphen and a digit (`a-1`, `-100`, `x-001`, `alpha_-1`, and the Unicode hyphen), while an
  underscore before a digit, a hyphen before a letter, and an en dash before a digit stay natural points.
- `LineBreaker_Break_ShortIdWiderThanLine_BreaksAtHyphenBeforeCharacters` (`PrintMark-LineBreaker-BreakLadder`,
  `PrintMark-LineBreaker-ShortTokensWhole`): `REQ-0123` in a line that holds `REQ-` and `0123` gives those two lines,
  each a fragment of the whole ID; `LineBreaker_Break_ShortIdPiecesStillTooWide_FallBetweenCharacters`: in a line
  narrower than `REQ` the pieces break between characters, nothing is lost, no line is wider than the width.
- `LineBreaker_Break_LongTokenHyphenBeforeDigit_NotARungThreePoint` and
  `LineBreaker_Break_LongTokenHyphenBeforeDigit_BreaksAtRungFourBeforeCharacters`
  (`PrintMark-LineBreaker-HyphenBeforeDigit`, `PrintMark-LineBreaker-BreakLadder`): a token with a natural point further
  on never breaks between `Manager-` and `001` and keeps `Manager-001_` whole when it fits, and 26 capitals followed by
  `-001` in a line that holds the capitals and the hyphen break at the hyphen (rung 4) before any character break.
- `LineBreaker_Break_WordDescendsAlone_NeighborsStayWhole` (`PrintMark-LineBreaker-BreakLadder`): in one text two IDs
  stay whole lines without fragments, a long name breaks at its natural points, and a 30-capital hash breaks between
  characters, every line within the width.
- `LineBreaker_Break_BreakTokensFalse_LegacyLongHyphenWrapKept` and
  `LineBreaker_Break_BreakTokensFalse_HonorsHintsAndStillBreaksBetweenCharacters`
  (`PrintMark-LineBreaker-BreakTokensOffHyphen`, `PrintMark-LineBreaker-BreakLadder`): without the flag a 30-character
  token still wraps after its hyphens (not before a digit, the standard Unicode UAX #14 wrap that the switch does not
  disable), a short hyphenated word stays whole, a word wider than the
  line breaks between characters with no fragment, and a zero-width space is still a break.
  The wrapped token and the digit case carry a fragment with the whole token and the mark that the word goes on, so no
  separating space is added to the extracted text, and a short token that breaks between characters has no fragment.
- `LineBreaker_Break_HyphenBeforeALineFeed_EndsTheWord` (`PrintMark-LineBreaker-StandardHyphenWrapKeepsToken`): a hyphen
  right before a line feed inside a text, with and without the flag, leaves no segment marked as going on, and the two
  lines are as written.
- `LineBreaker_Break_AtTheGlyphFloor_OneCharacterPerLineAndNothingDropped` (`PrintMark-LineBreaker-GlyphFloor`): at the
  width of the floor an ID, a test name, and a 64-character hash join back to the token and no line is wider than the
  floor.
- `LineBreaker_Break_EveryWidth_KeepsEveryCharacterInsideTheWidth` (`PrintMark-LineBreaker-BreakLadder`): four tokens,
  with and without the flag, at 64 widths from 6 to 480 points, join back to the token and no line is wider than the
  width (other than one glyph that is wider than the width).
- `LineBreaker_Break_SameInput_GivesTheSameLines` (`PrintMark-LineBreaker-BreakLadder`): the same text twice gives the
  same lines, widths, and fragments.
- `LineBreaker_Break_ZeroWidthSpace_BreaksWhereTheNextPieceDoesNotFitAndDrawsNothing`
  (`PrintMark-LineBreaker-ZeroWidthBreaks`): `alpha`, a zero-width space, and `beta` in a line that holds `alpha` but
  not both give the two lines, in a paragraph style and in a style that breaks tokens, and no line is wider than the
  width.
- `LineBreaker_Break_SoftHyphen_DrawsAHyphenWhereTheLineBreaks`,
  `LineBreaker_Break_SoftHyphen_WhenTheWordFitsDrawsNothing`, `LineBreaker_Break_SoftHyphen_UsesTheFontOfTheRun`, and
  `LineBreaker_Break_SoftHyphen_UsesTheSizeOfTheRun` (`PrintMark-LineBreaker-SoftHyphen`): a line that breaks at a soft
  hyphen ends with a hyphen and is as wide as the text and the hyphen measured in the font and size of the run (a bold
  run gives a bold hyphen, text of another size a hyphen of that size, a plain run before a bold one a plain hyphen), a
  word that fits has no hyphen, and no line holds the soft hyphen character.
- `LineBreaker_Break_SoftHyphen_NeverOverflowsAtAnyWidth` (`PrintMark-LineBreaker-SoftHyphen`): two soft hyphens in a
  text at about 60 widths from one letter to the whole text: no line is wider than the width, every letter is there,
  and a hyphen is only at the end of a line.
- `LineBreaker_Break_SoftHyphenUnderJustification_FillsTheLineWithTheHyphenIncluded`
  (`PrintMark-LineBreaker-SoftHyphen`): a justified line that ends at a soft hyphen is exactly as wide as the width with
  the hyphen in its natural width.
- `LineBreaker_Break_HintBeforeNaturalPoint_TokenBreaksAtTheHintFirst`,
  `LineBreaker_Break_SoftHyphenBeforeNaturalPoint_BreaksAtTheHintFirst`, and
  `LineBreaker_Break_SoftHyphenPieceTooWide_DescendsTheLadderWithTheHyphenReserved` (`PrintMark-LineBreaker-HintOrder`):
  `Foo_Bar`, a hint, and `Baz_Qux` in a style that breaks tokens break at the hint when both pieces fit (never at an
  underscore), use the natural points only inside a piece that does not fit, and a soft hyphen piece that is wider than
  a line breaks at its underscores with no line too wide.
- `LineBreaker_Break_BrokenTokenAtHints_EverySegmentCarriesTheWholeToken` and
  `LineBreaker_Break_HintInATokenThatFits_IsNotBrokenAndHasNoFragment` (`PrintMark-LineBreaker-ZeroWidthBreaks`,
  `PrintMark-LineBreaker-SoftHyphen`): the segments of a token that a hint and a soft hyphen broke over three lines all
  carry the whole token without the hint characters or the hyphen, the first starts it and the last ends it, and a token
  that fits a line has no fragment.
- `LineBreaker_Break_HintsAtTokenBoundariesAndDoubled_MakeNoOpportunityOrHyphen`,
  `LineBreaker_Break_HintAtTheBoundaryOfStyledItems_BreaksThere`, and
  `LineBreaker_Break_HintsWithoutTokenBreaking_AreHonoredAndCharactersBreakAsLastResort`
  (`PrintMark-LineBreaker-ZeroWidthBreaks`, `PrintMark-LineBreaker-SoftHyphen`): a hint at the start of a token, at its
  end, before a space, doubled, or next to a space makes no opportunity or hyphen, a zero-width space beats a soft
  hyphen beside it, a hint at the start of an item of another style breaks there, and without the flag the hints are
  honored and a piece wider than a line breaks between characters with nothing lost.
- `LineBreaker_NaturalWidthsLadder_HintRung_IsTheWidestPieceBetweenHints` and
  `LineBreaker_NaturalWidthsLadder_SoftHyphenWiderThanTheWord_IsNeverAboveTheWholeWidth`
  (`PrintMark-LineBreaker-HintMinimum`): the hint width of the pieces `alpha`, twice `beta`, and `gam` is the width of
  the middle piece (with `-` for the soft hyphen), the whole width ignores the hints, the widths are never above the
  one before, and a
  soft hyphen on a short word does not make the hint width wider than the whole width.
- `LineBreaker_Break_Hints_AreDeterministic` and `LineBreaker_RemoveBreakHints_RemovesBothCharacters`: the same text
  twice gives the same lines and fragments, and the helper that makes names removes both characters and keeps other
  text.
- `BlockLayouter_Layout_HintCharacters_SurviveInEveryBundledFamily` (`PrintMark-LineBreaker-ZeroWidthBreaks`): a code
  span with a zero-width space or a soft hyphen between its pieces, in each bundled family as the inline code font, is
  reported as nothing and has no hint character left in its segments, and in Liberation Mono (which has no glyph for the
  zero-width space) the pieces break at the hints, so the layout kept the characters for the line breaker.
