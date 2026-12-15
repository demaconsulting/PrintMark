## Theming Verification

This document describes the subsystem-level verification strategy for the Theming subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Theming/ThemingSubsystemTests.cs` that use the units of the subsystem
together, the way the compiler, layout, and rendering consume them: they create the default theme for each paper size
and assert on its completeness and consistency, layer a project theme and command-line options over the built-in theme
and bind the result, bind themes with unknown keys and wrong values, and expand the fields of a bound page template.
The unit-level behavior of each unit is verified in the tests of that unit (see the verification documents of *Theme*,
*BuiltInTheme*, *ThemeLayers*, *ThemeBinder*, *PageTemplate*, and *FieldTemplate*). No mocks are used; the subsystem
uses the YAML reader of the Project subsystem and the file scope as real collaborators, and the subsystem tests read
theme text rather than files so that they need no files.

### Test Environment

No setup beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A missing style or running text, a size that is not positive, a page
dimension or margin that is wrong, a text color without enough contrast, a difference between the two paper sizes other
than the page, a family that is not bundled, a variant that changes the default, a layer that changes a value it does
not name or that loses against a lower layer, a problem in a theme that is not reported or that stops a usable theme
from being produced, or a field that does not expand is a failure.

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
- `ThemingSubsystem_BuiltInLook_ContentStyles_AreAllProvided`: the built-in look binds without a problem and gives the
  default figure, bookmark, signatory, and revision styles and every kind of admonition.
- `ThemingSubsystem_Layers_ProjectThemeAndOptions_ChangeOnlyWhatTheyName`: a project theme that sets the body size and
  justification changes those two values and nothing else, and a command-line option wins over the theme file.
- `ThemingSubsystem_Binder_UnknownKeyAndBadValue_AreReportedAndThemeStillBinds`: an unknown key is a warning, a size
  that is not a number is an error, the good key applies, and the bad value keeps the built-in size.
- `ThemingSubsystem_PageTemplate_HeaderWithFields_ExpandsFromMetadata`: a template header with title and document
  number fields expands from the metadata, and a first page that is set to have no header has no row.
- `ThemingSubsystem_Layers_HeadingNumbersInTheme_GiveTheFormatAndDepth`: a theme that switches heading numbers on with a
  format and a depth numbers headings to that depth in that format.
