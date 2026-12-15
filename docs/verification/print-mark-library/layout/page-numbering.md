### PageNumbering Verification

This document describes the unit-level verification strategy for the `PageNumbering` unit.

#### Verification Approach

The unit is verified by unit tests in `Layout/PageNumberingTests.cs` that call `PageNumbering.Format` directly for every
style and for numbers on both sides of the ranges the styles can express. The unit is a pure function with a single
dependency, the enumeration of the styles, so nothing is mocked or stubbed. The page flow tests in
`Layout/PageFlowTests.cs` check the numbers on the pages of finished PDF files.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong digit, numeral, or letter form, a number that needs a style
it does not have and is not written in decimal digits, or a failure on any number is a failure.

#### Test Scenarios

- `PageNumbering_Format_UsesTheStyle`: decimal digits, lower-case and upper-case Roman numerals (4, 9, and 1994 give the
  subtractive forms), and lower-case and upper-case letters (1 is a, 26 is z, 27 is aa, 28 is bb, 52 is zz, 53 is aaa,
  and 54 is bbb, and the same in upper case: the letter repeats as in the PDF page-label convention).
- `PageNumbering_Format_NumberOutsideTheStyleRange_UsesDecimalDigits`: 0 in Roman, -3 in letters, and 4000 in Roman
  numerals are written in digits.
