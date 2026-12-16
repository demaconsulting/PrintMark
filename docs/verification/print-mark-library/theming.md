## Theming Verification

This document describes the subsystem-level verification strategy for the Theming subsystem.

### Verification Approach

The subsystem is verified by integration tests in `Theming/ThemingSubsystemTests.cs` that use the units of the subsystem
together, the way the compiler, layout, and rendering consume them: they create the default theme for each paper size
and assert on its completeness and consistency, layer a project theme and command-line options over the built-in theme
and bind the result, bind themes with unknown keys and wrong values, and expand the fields of a bound page template.
`Theming/ThemeFileTests.cs` is the second test file of the subsystem: it reads theme text through the layering and the
binder together (the precedence of the layers, the built-in theme in a layout, page templates with inheritance, slots,
and margins, and ignored and unknown keys) and also belongs to the review of the subsystem; the unit requirements of
`ThemeLayers` do not cite it. The
unit-level behavior of each unit is verified in the tests of that unit (see the verification documents of *Theme*,
*BuiltInTheme*, *ThemeLayers*, *ThemeBinder*, *PageTemplate*, and *FieldTemplate*). No mocks are used. The subsystem
tests use the YAML reader of the Project subsystem as a real collaborator and read theme text rather than files, so they
bind text and do not use a file scope; reading theme files and their `extends` chains through a file scope is verified
in the tests of the ThemeLayers unit.

### Test Environment

No setup beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A missing style or running text, a size that is not positive, a page
dimension or margin that is wrong, a text color without enough contrast against the background it is drawn on, a
difference between the two paper sizes other than the page, a command-line page size that does not replace the page
size of a theme, a family that is not bundled, a variant that changes the default, a layer that changes a value it does
not name or that loses against a higher layer, a constant that a lower layer keeps against a higher one or that the
metadata can change or read through `{theme.name}`, a problem in a theme that is not reported (with its source, line,
hint, and severity) or that stops a usable theme from being produced, or a field that does not expand is a failure.

### Test Scenarios

#### Page Size and Default Appearance

- `ThemingSubsystem_BuiltInTheme_EachPageSize_ProvidesCompleteTheme`: for Letter and A4, body text, code, all six
  heading levels, inline code, links, quotations, lists with bullets, rules, and the running header and footer are
  present with usable values.
- `ThemingSubsystem_BuiltInTheme_EachPageSize_HasPaperDimensionsMarginsAndContentArea`: the paper dimensions, the
  margins of 72 points, and the content area that they leave.
- `ThemingSubsystem_BuiltInTheme_PageSizes_DifferOnlyInPage`: Letter is wider and shorter than A4 and every other field
  is equal.
- `ThemingSubsystem_Layers_CommandLinePageSize_ReplacesThePageSizeOfTheTheme`: a command-line page size replaces the
  size of an A4 theme and of a Letter theme, also for the templates that inherit the default, and without the option the
  theme keeps its size.
- `ThemingSubsystem_BuiltInTheme_TextColors_HaveAccessibleContrastAgainstTheirBackground`: body, link, quotation,
  running text, and each heading color reach 4.5 to 1 against white paper, and code text does so against its panel.
- `ThemingSubsystem_BuiltInTheme_EveryTextBearingStyle_HasContrastOnItsBackground`: table cells, headers, and stripes,
  captions, table of contents title and entries, line numbers, admonition titles on their fills, and every code token on
  the code background reach 4.5 to 1, for both paper sizes.
- `ThemingSubsystem_BuiltInTheme_AllStyles_NameBundledFamilies`: every text style and the inline code family name one of
  the bundled families.
- `ThemingSubsystem_Binder_ThemeFontFamily_IsDefinedAndUsedByAStyle`: a family that a theme defines with two faces is
  available and used by the body and the headings, and the built-in look defines none.
- `ThemingSubsystem_BuiltInTheme_VariantWithOptions_DoesNotAffectDefault`: a variant with justified body text and
  numbered headings has the options and everything else of the default, and the original and a freshly created default
  are unchanged.

#### Content Styles

- `ThemingSubsystem_BuiltInLook_ContentStyles_AreAllProvided`: the built-in look binds without a problem and gives the
  default figure, bookmark, signatory, and revision styles and every kind of admonition.
- `ThemingSubsystem_ContentStyles_TablesAndCaptions_HaveDefaultsAndCanBeRestyled`,
  `ThemingSubsystem_ContentStyles_Figures_HaveDefaultsAndCanBeRestyled`,
  `ThemingSubsystem_ContentStyles_Navigation_HasDefaultsAndCanBeRestyled`,
  `ThemingSubsystem_ContentStyles_CodeHighlighting_HasDefaultsAndCanBeRestyled`,
  `ThemingSubsystem_ContentStyles_Admonitions_HaveDefaultsAndCanBeRestyled`,
  `ThemingSubsystem_ContentStyles_Signatories_HaveDefaultsAndCanBeRestyled`,
  `ThemingSubsystem_ContentStyles_Revisions_HaveDefaultsAndCanBeRestyled`: for each kind of content the values of the
  built-in look (table borders, header, stripes, caption position and label; figure alignment and label; bookmark and
  contents depth and leader; token palette, highlight, and listing label; the five admonitions; the signatory groups and
  columns; the revision columns and order) and the values that a project theme sets, with the values it does not name
  unchanged.

#### Layers and Diagnostics

- `ThemingSubsystem_Layers_ProjectThemeAndOptions_ChangeOnlyWhatTheyName`: a project theme that sets the body size and
  justification changes those two values and nothing else, and a command-line option wins over the theme file.
- `ThemingSubsystem_Layers_FourLayers_HigherWinsAndUnmentionedValuesAreUntouched`: a theme file, the overrides of a
  document, and a command-line option are layered over the built-in look; the higher layer wins over the lower one, and
  every section that no layer names equals the built-in section.
- `ThemingSubsystem_Binder_UnknownKeyAndBadValue_AreReportedAndThemeStillBinds`: an unknown key is a warning, a size
  that is not a number is an error, the good key applies, and the bad value keeps the built-in size.
- `ThemingSubsystem_Binder_Diagnostics_NameSourceLineHintSeverityAndCountOfEachProblem`: a misspelled section is a
  warning at its line with the closest key, a key of a later release is a warning of its own code, wrong values are
  errors with their lines, and a bad margin that two templates inherit is reported once.
- `ThemingSubsystem_Binder_LayeredThemes_UnknownKeysNameTheFileThatHoldsTheKey`: two theme files are layered over the
  built-in look, the first with an unknown section and an unknown key inside a style that the second changes too, the
  second with an unknown key of its own; each warning names the file and the line of its key (not the last file), and
  the valid value of the second file applies.

#### Page Templates and Fields

- `ThemingSubsystem_PageTemplate_SizeMarginsAndInheritance_ApplyPerTemplate`: a landscape A4 template with its own
  margins, and a template that inherits it and changes one margin.
- `ThemingSubsystem_PageTemplate_HeaderAndFooterRows_DifferOnOddEvenAndFirstPages`: odd, even, first, one row for both
  sides, and a suppressed first page.
- `ThemingSubsystem_PageTemplate_Layers_AreReadInPaintingOrder`: a rectangle, an image, and a watermark layer in order,
  with their side, opacity, rotation, and position over or under the content.
- `ThemingSubsystem_PageTemplate_Defaults_NameBodyCoverTocAndBackCover`: the built-in default part masters, and the
  masters that a theme names.
- `ThemingSubsystem_PageTemplate_HeaderWithFields_ExpandsFromMetadata`: a template header with title and document
  number fields expands from the metadata, and a first page that is set to have no header has no row.
- `ThemingSubsystem_Fields_MetadataPageAndMissingValues_ExpandOrAreReported`: title, number, version, date, and another
  key expand from the metadata, the page fields expand from a page context, and a field with no value is reported as
  information.
- `ThemingSubsystem_Fields_DefaultsBracesAndSyntax_FollowTheRules`: a default for a missing field, literal braces, and a
  malformed field that is reported as an error.

#### Theme Constants and Cell Alignment

- `ThemingSubsystem_Constants_LayerAndAreNotChangedByMetadata`: constants of a theme file and of the overrides are
  layered and bound (the overrides win by name and the others are kept), `{theme.name}` expands from them in a field
  text, and metadata that carries values under the same names (as a key, and as a map named `theme`) does not change
  any constant; the hidden metadata key is reported as a warning.
- `ThemingSubsystem_Constants_NestedNamesInvalidInputAndFieldRules_FollowTheRules`: a `constants` section with nested
  maps and a list is flattened to dotted names (`org.unit.code`, `tags.1`), `none` is an empty constant, a name that is
  not valid and a section that is not a map are `PM0012` errors with the file and the line (the valid constants are
  kept), and a field reads a constant with a default, with literal braces, through the value filter of its place, and
  reports one that is not defined as a missing field (`PM0015`).
- `ThemingSubsystem_Fields_ThemeNamespace_WinsOverMetadataKeyTheme`: a metadata map named `theme` does not reach
  `{theme.name}`, which gives the constant and a bad-field warning, while the bare `{theme}` still reads the metadata.
- `ThemingSubsystem_PageTemplate_CellValign_BindsFromFooterRowAndCell`: a footer whose odd row sets `valign: bottom`
  with a two-line left cell and a right cell that sets `top` binds the alignment on the row and on the cell, and the
  left cell carries none.
- `ThemingSubsystem_PageTemplate_CellValign_PrecedenceMiddleDefaultAndInvalid`: the alignment of a cell wins over the
  one of its row, the row (`odd` or `even`) over `all`, and `all` over the footer itself; `middle` is bound; a template
  that writes none binds none (the layout reads that as top); and a value that is not `top`, `middle`, or `bottom` is a
  `PM0012` error with the file and the line, at the cell and at the row, while the cell is still bound.
- `ThemingSubsystem_HeaderFooter_OffsetInsetAlignAndInherit_BindFromThemeFiles`: a theme file binds the offset of the
  rule of a header and of a cell, the inset of a header (a map with a negative side) and of a footer (one length), and
  the alignment of a cell into the page template; a cover that inherits the body and says `header: inherit` and
  `footer: inherit` carries the header (with its inset, offset, and cell alignment) and the footer of the body, a
  template that inherits without the words inherits as before, and the default template has none of the new values.
- `ThemingSubsystem_HeaderFooter_InvalidValues_ReportFileAndLine`: an offset in percent, an inset side in `em` and one
  beyond 200 points, an alignment of `justify`, and `footer: inherit` on the default template are five `PM0012` errors
  with the file and the line of the value; the rest of the theme still binds, the rule of the header has no offset and
  its inset is zero on both sides (nothing wrong was taken over).
- `ThemingSubsystem_HeaderFooter_InheritOnContentsTemplate_TakesTheParentFurnitureOrReports`: a contents template that
  inherits the body and says `header: inherit` takes the header of the body in place of the none of the built-in
  contents template, without the word it keeps none, and `footer: inherit` where the body says `footer: none` is one
  `PM0012` error at its line and the contents template has no footer.
- `ThemingSubsystem_Navigation_TocPresentationKeys_BindFromThemeFiles`: a theme file binds `page-numbers: false`, a
  connector with a glyph, a color, and the levels `[3, 2]` (kept as 2 and 3), and the indents 0 and 30 of `toc-1` and
  `toc-2` (`toc-3` has none), while a theme that writes none of them has page numbers, no connector, and no indent.
- `ThemingSubsystem_Navigation_TocPresentationKeys_InvalidValuesReportFileAndLine`: `page-numbers: maybe`, a glyph of
  two characters, and an indent of 500 are three `PM0012` errors with the file and the line of the value, `indent` on
  `toc-title` is an unknown key at its line, the built-in values stay, a connector with only a glyph gets the default
  levels 2 to 6, and `connector: none` removes a connector.
- `ThemingSubsystem_Navigation_TocConnector_LayeredOverrides_RecoverToTheBuiltInLook`: with a valid connector in a base
  layer, a higher layer that writes only a color changes only the color; a higher layer that writes a glyph of two
  characters, a color that is not one, or an empty list of levels gives one `PM0012` error that names the file and line
  of that layer, and no connector is in effect (the connector of the built-in look, because the layers are merged key by
  key before the values are read).
- `ThemingSubsystem_TextTransform_BindsOnBlockTableAndCaption_NotOnCode`: `lowercase` on the body, `uppercase` on `h2`,
  `furn`, the table, and the caption are bound (the other headings have none), `uppercase` on the code style is an
  unknown key at its line, `caps` on `h3` is one `PM0012` error at its line, and there is no later-feature note.
- `ThemingSubsystem_TextTransform_ContentsAndCustomStyles_BindAndInherit`: with a lower-case body and an upper-case
  `h1`, the contents title follows `h1`, the level 1 style states its own, the levels without a key follow the body
  (and a level that says `none` has none), a custom style that states `uppercase` is bound and one that states none has
  none, and a theme that states nothing has none on every contents style.
- `ThemingSubsystem_Table_NewKeys_BindFromThemeFiles`: a theme file binds `borders: vertical`, a frame color named from
  the palette, `valign: middle`, `stripe-start: odd`, a padding of four sides, and a width of 80% into the table style,
  while a theme that writes none of them has the built-in table style with the frame in the color of the lines, text at
  the top, stripes from the second row, and the whole width.
- `ThemingSubsystem_Table_NewKeys_InvalidValuesReportFileAndLine`: a border mode `dotted`, a `valign` of `center`, a
  `stripe-start` of `third`, a padding of three numbers, a width of 120%, and a frame color `red` are six `PM0012`
  errors, each with the file and the line of its value, and the built-in table style stays.
- `ThemingSubsystem_LetterSpacing_BindsFromThemeFilesAndReportsInvalid` (`PrintMark-Theming-LetterSpacing`): a theme
  file binds a letter spacing in ems on the body, in points on a heading, on a contents level, on the furniture, and on
  the caption; the contents levels, the table, and the caption that state none follow the body; the key on `code` is one
  unknown key at its line; there is no later-feature note; and a value of 90 on a heading is one `PM0012` error at its
  line that keeps the built-in look.
- `ThemingSubsystem_NumberGap_BindsFromThemeFilesAndReportsInvalid` (`PrintMark-Theming-NumberGap`): a theme file binds
  a list of two gaps for the headings and one for the contents; a theme that states none has none; a gap of `10%` and a
  list with `2em` are `PM0012` errors at their lines.
- `ThemingSubsystem_InlineCodeAndList_BindFromThemeFilesAndReportInvalid` (`PrintMark-Theming-InlineCodeAndListStyle`):
  a theme file binds an inline code size, color, and background (a palette name) and a list line height, a theme that
  states none has the built-in look, and an inline code size together with a scale and a line height of 9 are `PM0012`
  errors at their lines.
- `ThemingSubsystem_RuleContentGap_BindsFromThemeFilesAndReportsInvalid` (`PrintMark-Theming-RuleContentGap`): a header
  rule with a gap of zero is bound for its template and for a template that inherits it, a footer rule without a gap has
  none, and a gap of `4em` is a `PM0012` error at its line.
- `ThemingSubsystem_CharacterStyles_BindInTemplatesAndReportUnknownClass` (`PrintMark-Theming-CharacterStyles`): a theme
  file binds two classes, a page template adds a third to its own copy of the theme only, a theme without spans has
  none, and an undefined class in a header cell is one `PM0012` error at the line of the cell.
- `ThemeFile_Spans_MergeAcrossLayersAndStyleAHeaderCell` (`PrintMark-Theming-CharacterStyles`): two theme layers merge
  their classes by class and by key (the upper layer changes the color of one class and adds another), a header cell
  that names both is placed with the merged styles, and a class that no layer defines is one `PM0012` error at the line
  of the text in its file.

#### Heading Numbers

- `ThemingSubsystem_Layers_HeadingNumbersInTheme_GiveTheFormatAndDepth`: a theme that switches heading numbers on with a
  format and a depth numbers headings to that depth in that format.
- `ThemingSubsystem_Layers_HeadingNumbersOption_SwitchesNumbersOn`: the command-line option switches numbers on over a
  theme that leaves them off.

#### Signatory Layout

- `ThemingSubsystem_SignatoryLayout_Binds` (`PrintMark-Theming-SignatoryLayout`): a theme with the stacked layout, two
  row templates (one with a span class that the theme defines and a line token of 40 characters), a signer gap, an
  underscore line with a length, an empty text with an alignment and two columns, and a cover layer that asks for the
  table binds without a diagnostic and has those values; a theme with a layout of `wide`, a signer gap of -3, and a line
  length of 0 gives three `PM0012` errors at lines 3, 4, and 5 of the theme file.
