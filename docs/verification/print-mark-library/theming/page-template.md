### PageTemplate Verification

This document describes the unit-level verification strategy for the `PageTemplate` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/PageTemplateTests.cs`. The tests create the values of the unit by hand
(margins, slot sets, layers, and page masters) and call the rules that belong to them (`Margins.Frame`,
`SlotSet.RowFor`, `HeadingNumbering.FormatNumber`), so that they depend only on the unit under test and on the value
types of the Theme unit that it uses (colors, lengths, insets). They do not use the theme file binder, the built-in
theme, or the layout stage, and nothing is mocked. Reading theme files into these values is verified with the
ThemeBinder unit, and the use of the values by layout with the Paginator and PageLayerPainter units.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A content frame that differs from the page less the margins, a
percentage that is taken of the wrong page dimension, a frame whose width changes between recto and verso pages, a
negative frame size, a header or footer row that is chosen for the wrong side or page role, a layer that loses its
order, place, side, condition, or opacity, a heading number that does not follow its format and depth, a cell or row
that does not carry its vertical alignment (or has one that was not given), a rule, header, footer, or cell that does
not carry its offset, inset, or alignment (or has one that was not given), or a default that differs from the
documented one is a failure.

#### Test Scenarios

##### Content frame

- `PageTemplate_Frame_PlainMargins_IsPageMinusMarginsOnEverySide`: on a 600 by 800 page, margins of 50, 40, 60, and 30
  with a gutter of 10 give a frame at 40, 50 of 520 by 690 on recto and on verso.
- `PageTemplate_Frame_PercentMargins_AreTakenOfThePage`: percentages of the width are used for left and right, and
  percentages of the height for top and bottom.
- `PageTemplate_Frame_PhysicalUnits_AreConvertedToPoints`: an inch and 25.4 millimeters are both 72 points.
- `PageTemplate_Frame_MarginsLargerThanPage_LeaveEmptyFrame`: margins that exceed the page give a frame of width and
  height zero.
- `PageTemplate_Frame_MirroredMargins_ShiftFrameOnVersoAndKeepWidth`: an inside of 90 (margin and gutter) and an outside
  of 36 put the frame at 90 on recto and at 36 on verso, with equal width and height.

##### Header and footer rows

- `PageTemplate_RowFor_BodyPages_FollowTheSide`: odd row on recto, even row on verso, for body and blank pages.
- `PageTemplate_RowFor_FirstRow_IsUsedOnFirstPagesOnly`: the first row is chosen for first pages of both sides and no
  other page.
- `PageTemplate_RowFor_FirstWithoutOwnRow_FallsBackToTheSideRow`: a first page without its own row gets the odd or even
  row.
- `PageTemplate_RowFor_SuppressedFirst_HasNoRowOnFirstPagesOnly`: a suppressed first page has no row; other pages keep
  theirs.
- `PageTemplate_RowFor_SideWithoutRow_ReturnsNull`: a side without a row has none and does not borrow the other.

##### Page master and layers

- `PageTemplate_Master_CarriesGeometrySlotsAndFurniture`: a master created with a header of left, center, and right
  cells, a style, a rule, a badge, and distances returns all of them.
- `PageTemplate_Master_WithoutContent_StillHasFrame`: a master with no flowing content keeps its margins and the frame
  that they give.
- `PageTemplate_Master_FooterSlotModel_ChoosesOddEvenFirstAndBothSides`: a footer with rows of its own for odd, even,
  and first pages gives each by side and role, and a header whose one row serves both sides gives the same row on both
  and none on a suppressed first page.
- `PageTemplate_Master_CellValign_IsCarriedByCellAndRow`: a cell and a row carry the vertical alignment that they were
  created with (bottom or middle), a cell or row created without one has none (null), and the choice of the row for a
  page is not changed by it.
- `PageTemplate_RuleSpec_Offset_DefaultsNull`: a rule created without an offset has none (null), one created with an
  offset of 9 keeps it in a header, and the two rules are not equal.
- `PageTemplate_SlotSet_Inset_DefaultsNone`: a header or footer created without an inset has none (null), and one
  created with a left of -6 and a right of 12 keeps both values.
- `PageTemplate_SlotCell_Align_IsCarriedAndDefaultsNull`: a cell created with a right alignment carries it, and a cell
  created without one (or with only a vertical alignment) has none.
- `PageTemplate_Layers_KeepOrderPlacementConditionAndOpacity`: a background, a logo restricted to recto pages, a
  conditional rotated watermark, and a signatory layer keep their order and what they were created with.
- `PageTemplate_Layers_LineRowAndRuleLayers_KeepPlacementAndOrder`: a line layer, a row layer, and a rule layer keep
  their order, place, side, condition, opacity, rule look, and whether they hang from the bottom edge.
- `PageTemplate_Collections_SourceListsChangedAfterwards_DoNotReachTheValues`: the lines of a cell, the paragraphs of a
  text layer, the groups and columns of a signatories layer, and the layers of a master are copies: changing the source
  lists afterwards does not change them, and the exposed lists throw when changed through their list interface.
- `PageTemplate_Collections_WithExpressionAndNull_AreCopiedOrRejected`: a list given through a `with` expression is
  copied, absent group and column lists stay absent, and a missing list of lines or layers is rejected.

##### Heading numbers and defaults

- `PageTemplate_HeadingNumbers_FormatAndDepth_AreHonored`: the format `{1}.{2}` with depth 2 gives 3, then 3.2, and no
  number at depth 3.
- `PageTemplate_HeadingNumbers_FormatText_IsKeptUpToTheDepthOfTheHeading`: text around placeholders is kept and nothing
  after the placeholder of the depth is shown.
- `PageTemplate_HeadingNumbers_FormatWithoutPlaceholderOfDepth_FallsBackToDottedNumber`: a format without the
  placeholder of the depth gives dotted numbers.
- `PageTemplate_HeadingNumbers_Default_IsOffAndDottedSixLevels`: the default is off, six levels deep, and dotted when
  switched on.
- `PageTemplate_Defaults_Typography_IsKerningRaggedRightAndTwoLineControl`: kerning on, justification off, two widow and
  two orphan lines.
- `PageTemplate_Defaults_PartTemplates_NameTheBuiltInMasters`: body, cover, toc, and back-cover are the default masters,
  and there is no blank master.
- `PageTemplate_HeadingNumbering_Gap_DefaultsToNullAndComparesByContent` (`PrintMark-PageTemplate-HeadingNumberGap`):
  the numbering has no gap by default, the number format is the same with and without a gap, a gap gives a distance for
  each level (the last for the deeper levels) from a private copy of its lengths, two gaps with the same lengths are
  equal with the same hash code, and an empty list and a null list are rejected.
- `PageTemplate_LevelGaps_OneToSixLengths_AreAcceptedAndOtherCountsRejected`
  (`PrintMark-PageTemplate-HeadingNumberGap-Levels`): a list of one length and a list of six lengths are accepted (the
  sixth also serves a seventh level), a list of seven lengths and one of twenty are rejected with `ArgumentException`
  that names the argument, and so is an empty list.
- `PageTemplate_HeadingNumbering_Suffix_DefaultsToNullAndComparesByContent`
  (`PrintMark-PageTemplate-HeadingNumberSuffix`): the numbering has no suffix by default and an empty text for every
  level, the number from the format is bare with and without a suffix, the suffix of a level is its entry and an empty
  text beyond the list and for level 0, the list is a private copy, two lists with the same texts are equal with the
  same hash code and differ from a shorter list, and the numbering with a suffix differs from the default.
- `PageTemplate_LevelSuffixes_AtMostSixTexts_AreAcceptedAndMoreRejected` (`PrintMark-PageTemplate-HeadingNumberSuffix`):
  an empty list and a list of six texts are accepted (the seventh level has an empty text), a list of seven is rejected
  with `ArgumentException` that names the argument, and a null list with `ArgumentNullException`.
- `PageTemplate_RuleSpec_ContentGap_DefaultsToNull` (`PrintMark-PageTemplate-RuleContentGap`): a rule has no content gap
  unless given, a gap of zero is a gap and makes the rule unequal to one without, and a rule built with the original
  members equals one with a null gap.
- `PageTemplate_SignatoriesLayer_LayoutAndRows_DefaultToNullAndAreCopied`
  (`PrintMark-PageTemplate-SignatoriesLayerLayout`): a signatories layer has no layout and no rows unless given, copies
  the rows it is given (a row added later is not in the layer), keeps the rows of a `with` expression as a copy, cannot
  be changed through its list interface, and rejects a list that holds a null row.
- `PageTemplate_SignatoriesLayer_EmptyRows_DefaultToNullAndAreCopied` (`PrintMark-PageTemplate-SignatoryEmptyRows`): a
  signatories layer has no empty rows unless given, copies the rows it is given, keeps an absent list absent through a
  `with` expression, cannot be changed through its list interface, rejects a list that holds a null row, and is unequal
  to a layer without them (the lists are not compared by content, as for `Rows`).
- `PageTemplate_SignatoriesLayer_Continuation_DefaultsToNullAndTakesPartInEquality`
  (`PrintMark-PageTemplate-SignatoriesLayerContinuation`): a signatories layer has no continuation template and title
  unless given, a `with` expression sets them, and two layers that differ in either are not equal.
- `PageTemplate_SignatoriesLayer_ContinuationBox_DefaultToInheritAndInsideAndAreKept`
  (`PrintMark-PageTemplate-SignatoriesLayerContinuationBox`): a signatories layer has no border of its own for its
  continuation pages and the title inside the box unless given, a `with` expression sets them and the values are kept as
  given (a border with a color and width, a border without a color, the title above the box).
- `PageTemplate_SignatoriesLayer_ContinuationBox_TakePartInEquality`: a unit regression test of the value type that no
  requirement depends on; two layers that differ in the border of their continuation pages or in the place of the
  repeated title are not equal.
- `PageTemplate_Box_LimitsAndLayerEdges_AreValues` (`PrintMark-PageTemplate-BoxLimitsAndLayerEdges`): a box has no
  limit, no edge, and no fit unless given, two boxes with the same limits and edge are equal, a box with another gap,
  another greatest height, or the fit is not equal to it, and an anchored box carries a greatest height too.
