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

All scenarios below pass on every target framework. A missing style or running text, a size that is not positive, a page
dimension or margin that is wrong, a text color without enough contrast, a difference between the two paper sizes other
than the page, a family that is not bundled, or a variant that changes the default is a failure.

### Test Scenarios

- `ThemingSubsystem_BuiltInTheme_EachPageSize_ProvidesCompleteTheme`: for Letter and A4, body text, code, all six
  heading levels, inline code, links, quotations, lists with bullets, rules, and the running header and footer are
  present with usable values.
- `ThemingSubsystem_BuiltInTheme_EachPageSize_HasPaperDimensionsMarginsAndContentArea`: the paper dimensions, the
  margins of 72 points, and the content area that they leave.
- `ThemingSubsystem_BuiltInTheme_TextColors_HaveAccessibleContrastAgainstTheirBackground`: body, link, quotation,
  running text, and each heading color reach 4.5 to 1 against white paper, and code text does so against its panel.
- `ThemingSubsystem_BuiltInTheme_PageSizes_DifferOnlyInPage`: Letter is wider and shorter than A4 and every other field
  is equal.
- `ThemingSubsystem_BuiltInTheme_AllStyles_NameBundledFamilies`: every text style and the inline code family name one of
  the bundled families.
- `ThemingSubsystem_BuiltInTheme_VariantWithOptions_DoesNotAffectDefault`: a variant with justified body text and
  numbered headings has the options and everything else of the default, and the original and a freshly created default
  are unchanged.
