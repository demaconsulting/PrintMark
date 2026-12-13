### BuiltInTheme Verification

This document describes the unit-level verification strategy for the `BuiltInTheme` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/BuiltInThemeTests.cs` that create the default theme and assert on its
values: page dimensions, typography, colors, running text, bundled families, and repeatability. The `Theme` unit and its
`Rgb` contrast function are documented dependencies and are used for real. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong page dimension, a heading that does not shrink, a text color
below the contrast threshold, an unbundled family, or two different results for the same page size is a failure.

#### Test Scenarios

- `BuiltInTheme_Create_PageSize_HasPaperDimensionsAndOneInchMargins`: Letter is 612 by 792 points, A4 is 595.28 by
  841.89 points, with margins of 72 points and the matching content area.
- `BuiltInTheme_Create_UndefinedPageSize_ThrowsArgumentOutOfRangeException`: an undefined size is rejected.
- `BuiltInTheme_Create_TextStyles_UseBundledFamilies`: every text style names a bundled family; code and inline code use
  the fixed-pitch family and body text uses the sans-serif family.
- `BuiltInTheme_Create_Headings_AreBoldAndShrinkWithLevel`: six bold heading styles with strictly decreasing sizes that
  never fall below body size.
- `BuiltInTheme_Create_TextColors_MeetAccessibleContrast`: body, heading, code, running, quotation, and link colors have
  a contrast ratio of at least 4.5 against white, and the code text against its panel.
- `BuiltInTheme_Create_Furniture_HasTitleHeaderAndPageFooterInsideMargins`: the header is the title, the footer is
  "Page N of M", and both distances are smaller than the margins.
- `BuiltInTheme_Create_Defaults_HaveBulletsAndUnnumberedHeadings`: bullets exist, headings are unnumbered, body is left
  aligned.
- `BuiltInTheme_Create_SamePageSizeTwice_GivesEqualValues`: two calls give equal values; A4 differs from Letter only in
  the page.
