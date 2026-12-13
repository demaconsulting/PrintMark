### Theme Verification

This document describes the unit-level verification strategy for the `Theme` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeTests.cs`. The tests build a small `Theme` by hand (with distinct
values for each heading level, so that reads can be told apart) and do not use `BuiltInTheme`, so that they depend only
on the unit under test. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong content area, a heading style of the wrong level, an invalid
level or color text that is accepted, or a variant that changes its original is a failure.

#### Test Scenarios

- `Theme_PageSetup_ContentArea_IsPageMinusMargins`: a 600 by 800 page with margins of 50, 40, 60, and 30 has a content
  area of 530 by 690.
- `Theme_GetHeading_ValidLevel_ReturnsStyleOfThatLevel`: levels one to six return the style supplied for each level.
- `Theme_GetHeading_LevelOutOfRange_ThrowsArgumentOutOfRangeException`: levels below one and above six are rejected.
- `Theme_WithExpression_ProducesVariantAndLeavesOriginalUnchanged`: a variant with justified body and numbered headings
  carries the changes and the original keeps its values.
- `Theme_Rgb_FromHex_ValidText_ReturnsComponents`: black, white, and a lower-case color parse to their components.
- `Theme_Rgb_FromHex_InvalidText_ThrowsFormatException`: text that is not a number sign and six hexadecimal digits is
  rejected.
- `Theme_Rgb_FromHex_Null_ThrowsArgumentNullException`: null is rejected.
- `Theme_Rgb_ContrastRatio_ExtremesAndSymmetry`: black on white is 21, a color against itself is 1, the order of the
  arguments does not matter, and a mid grey on white is close to 4.5.
