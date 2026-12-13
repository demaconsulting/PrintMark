## Theming Verification

This document describes the subsystem-level verification strategy for the Theming subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Theming/ThemingSubsystemTests.cs` that use the `Theme` and
`BuiltInTheme` units together, the way layout and rendering consume them: they create the default theme for each paper
size and assert on the completeness and consistency of the result, and they derive a variant to prove the default is not
affected. No mocks are used; the subsystem has no dependencies outside its own units and the .NET base class library.

### Test Environment

No setup beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A missing style, a size that is not positive, a difference between
the two paper sizes other than the page, a family that is not bundled, or a variant that changes the default is a
failure.

### Test Scenarios

- `ThemingSubsystem_BuiltInTheme_EachPageSize_ProvidesCompleteTheme`: for Letter and A4, the content area is positive,
  all six heading levels and every other block style are present with positive sizes, and a footer exists.
- `ThemingSubsystem_BuiltInTheme_PageSizes_DifferOnlyInPage`: Letter is wider and shorter than A4 and every style is
  equal.
- `ThemingSubsystem_BuiltInTheme_AllStyles_NameBundledFamilies`: every text style and the inline code family name one of
  the bundled families.
- `ThemingSubsystem_BuiltInTheme_VariantWithOptions_DoesNotAffectDefault`: a variant with justified body text and
  numbered headings has the options and a freshly created default does not.
