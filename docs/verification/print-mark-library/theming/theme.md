### Theme Verification

This document describes the unit-level verification strategy for the `Theme` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeTests.cs`. The tests build a small `Theme` by hand (with distinct
values for each heading level, so that reads can be told apart) and do not use `BuiltInTheme`, so that they depend only
on the unit under test. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong content area, a style that does not carry its supplied
values, a heading style of the wrong level, a level or a heading count other than six that is accepted, a color text
that is not exactly #RRGGBB and is accepted, a theme that changes when a list that was supplied for it is changed, or a
variant that changes its original is a failure.

#### Test Scenarios

- `Theme_PageSetup_ContentArea_IsPageMinusMargins`: a 600 by 800 page with margins of 50, 40, 60, and 30 has a content
  area of 530 by 690.
- `Theme_Styles_EveryStyleFamily_ReturnsTheValuesSupplied`: body text, code, inline code, link, quotation, list, rule,
  and furniture styles return the values they were created with.
- `Theme_GetHeading_ValidLevel_ReturnsStyleOfThatLevel`: levels one to six return the style supplied for each level.
- `Theme_GetHeading_LevelOutOfRange_ThrowsArgumentOutOfRangeException`: levels 0, 7, and the extremes of the integer
  range are rejected; levels 1 and 6 are accepted.
- `Theme_Headings_NotExactlySix_AreRejected`: a heading list of none, five, or seven styles, or null, is rejected on
  creation and in a `with` variant, and level 7 stays rejected.
- `Theme_Headings_SuppliedListChangedAfterwards_ThemeIsUnchanged`: replacing and removing entries of the supplied list
  does not change the theme.
- `Theme_Headings_ReadBack_CannotBeModifiedAndVariantsDoNotShare`: the list read back throws on modification, and a
  variant with other headings neither changes the original nor follows later changes of its supplied list.
- `Theme_ListStyle_Bullets_AreCopiedReadOnlyAndNeverEmpty`: the bullets are copied, read-only, and never empty or null.
- `Theme_Equality_SameValuesInSeparateLists_IsEqual`: themes and list styles from separate equal lists are equal with
  equal hash codes, and a different entry in either list makes them unequal.
- `Theme_WithExpression_ProducesVariantAndLeavesOriginalUnchanged`: a variant with justified body and numbered headings
  carries the changes and the original keeps its values.
- `Theme_Rgb_FromHex_ValidText_ReturnsComponents`: black, white, and a lower-case color parse to their components.
- `Theme_Rgb_FromHex_InvalidText_ThrowsFormatException`: text that is not a number sign and six hexadecimal digits is
  rejected.
- `Theme_Rgb_FromHex_Null_ThrowsArgumentNullException`: null is rejected.
- `Theme_Rgb_ContrastRatio_ExtremesAndSymmetry`: black on white is 21, a color against itself is 1, the order of the
  arguments does not matter, and a mid grey on white is close to 4.5.
