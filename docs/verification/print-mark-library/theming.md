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
`ThemeLayers` do not cite it. Its tests are named `ThemingSubsystem_*` like those of the other file, and they lay out a
document with the Layout subsystem (`FontLibrary`, `Paginator`) after binding, a dependency that exists only in tests
and is documented and justified in the *Interfaces* section of the Theming design. The unit-level behavior of each unit
is verified in the tests of that unit (see the verification documents of *Theme*, *BuiltInTheme*, *ThemeLayers*,
*ThemeBinder*, *PageTemplate*, and *FieldTemplate*). No mocks are used. The subsystem tests use the YAML reader of the
Project subsystem as a real collaborator and read theme text rather than files, so they bind text and do not use a file
scope, except the scenarios of theme sources that name fonts and images, which use a scope on a scratch folder; reading
theme files and their `extends` chains through a file scope is verified in the tests of the ThemeLayers unit.

### Test Environment

No setup beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A missing style or running text, a size that is not positive, a page
dimension or margin that is wrong, a text color without enough contrast against the background it is drawn on, a
difference between the two paper sizes other than the page, a command-line page size that does not replace the page size
of a theme, a family that is not bundled, a variant that changes the default, a layer that changes a value it does not
name or that loses against a higher layer, a constant that a lower layer keeps against a higher one or that the metadata
can change or read through `{theme.name}`, a problem in a theme that is not reported (with its source, line, hint, and
severity) or that stops a usable theme from being produced, a wrong value of a letter spacing, rule gap, character style
(PM0012, and PM0018 for a font family that does not exist), or signatory option that is not reported with its file and
line, that is not discarded for the default, or an option whose default, accepted values, or layer precedence differ
from the requirement, a connector, leader, row gap, small capitals, or kept-space key that does not bind in a theme
file, a layer, or the styles of a page template, a restated default that changes a bound style, a character class that
is named and not defined without one error for each text, or a field that does not expand is a failure.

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
- `ThemingSubsystem_Binder_FontWeights_AreBoundLayeredAndChecked` (`PrintMark-Theming-FontWeights`, in
  `ThemingSubsystemTests.Weights.cs`): two theme files over the built-in look: the weights of the lower file (keywords
  and numbers for the body, a heading, a custom style, and a span class) are bound; a higher file that states `bold`
  over a lower `weight` (and `weight` over a lower `bold`) replaces it without a diagnostic; a heading that states
  `bold` and a contradicting `weight` is one `PM0012` warning that names the style and the file with the weight of the
  `weight` key; a weight `heavy` is one `PM0012` error that leaves the weight of the built-in heading; and a family with
  a light slot and an extra-bold italic slot has those files with their weight and slant.
- `ThemingSubsystem_Binder_FaceOrigins_NameTheStylesThatAsk` (`PrintMark-Theming-FaceOrigins`, in
  `ThemingSubsystemTests.Weights.cs`): two theme files over the built-in look, the lower one with a Light body, a Light
  `h1`, and a Light span class and the higher one with a Thin `h1`: the notes name `lower.theme.yaml` line 3 for the
  body, `higher.theme.yaml` line 3 for `h1` with the weight 100 (the higher file wins, and the lower weight is not
  noted), and `lower.theme.yaml` line 5 for the span class, and the body and heading that are bound are the same as
  without the record.
- `ThemingSubsystem_Binder_ThemeFontFamily_IsDefinedAndUsedByAStyle`: a family that a theme defines with two faces is
  available and used by the body and the headings, and the built-in look defines none.
- `ThemingSubsystem_Binder_FallbackFonts_AreBoundCheckedAndLayered` (`PrintMark-Theming-FallbackFonts`): a theme that
  defines two fonts and names three in `typography.fallback-fonts` has the two in order and one error that names the key
  and the unknown name, a higher layer with one name replaces the list (the font of the lower layer stays defined), and
  the built-in look has no fallback fonts.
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
- `ThemingSubsystem_Layers_ThemeSources_SitAboveTheBuiltInThemeAndBelowTheCommandLine`: two theme sources given as text
  are layered over the built-in look; the later wins for the page size, the justification of the earlier survives, and a
  command-line page size and justification win over both.
- `ThemingSubsystem_Layers_ThemeSourceProblems_AreReportedNamingTheSourceAndTheOthersStillApply`: five theme sources
  (no header, empty, only a comment, an `extends` of a file, and a good one that extends `default`) give one entry each,
  null for the four that cannot be used, one `PM0012` error for each of them that names the source (the empty one says
  it is empty), the good one applies (widows 3), and the skipped ones change nothing (justification stays off).
- `ThemingSubsystem_Layers_ThemeSourceFontsAndImages_AreFoundInTheBaseFolderThenOnTheResourcePathThroughTheScope`: with
  a scope, the font and an image that a source names are found in its base folder (`assets/...`) and an image that only
  a resource folder holds is taken from there (`res/hero.png`), with no diagnostic from this stage; without a scope the
  paths of the bound theme stay as written. That the same holds for files held in memory or a resolver of the theme is
  proved through the compiler (`PrintMark-ThemeLayers-ThemeResources`, see *Compiler Verification*).
- `ThemingSubsystem_Layers_ThemeSourceImage_InAFolderTheScopeRefuses_IsNotUsed`: with a scope contained in a folder, a
  base folder beside it that holds the image is refused and counts as not holding it, so the image of the resource
  folder is used and nothing is thrown or reported by this stage, while a trusted scope finds the image in the base
  folder (the later stages report a file that cannot be read when the compilation uses it).
- `ThemingSubsystem_Layers_HostTheme_AssetsComeFromTheFolderOfTheThemeFileAndNowhereElse`: a host theme (made from a
  file with a trusted host scope) is layered and bound with a resource folder that holds a logo of the same name; the
  typed theme names the logo beside the theme file, the assets read it from there with the text of that file, and
  neither the logo of the resource folder, nor a file of the base folder, nor a parent-segment path to it is reachable
  through the assets (a miss for each).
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
- `ThemingSubsystem_Fields_ConditionalGroups_AreWrittenOrLeftOutAsAWhole` (`PrintMark-Theming-ConditionalGroups`):
  `{docnumber}{? Rev {docrev}}` reads "TBD00000 Rev B" with a revision and "TBD00000" without one, a doubled brace
  before a question mark is literal text, and a nested group and a group that is never closed are two errors.
- `ThemingSubsystem_Fields_FieldNames_ListTheFieldsOfATemplateWithoutValues` (`PrintMark-Theming-FieldNames`):
  `{docnumber}{? Rev {docrev}} {{literal}} {edition|First} {note|}` lists `docnumber`, `docrev` (from the group),
  `edition` with a default, and `note` with an empty default, and a template of text with doubled braces lists nothing.
- `ThemingSubsystem_LayerBox_LimitsAndEdges_AreBoundFromAThemeFile` (`PrintMark-Theming-LayerBoxLimits`): a title, an
  approvals layer with `top: {below: title, gap: 12pt}`, `bottom: 66`, `height: auto`, `min-height: 40`, and
  `max-height: 300`, and a layer with `bottom: {above: approvals, gap: 6pt}` bind from a theme file without a report
  into the edges, the fit, and the limits, and the first layer has none of them.
- `ThemingSubsystem_LayerBox_BadReferences_AreRefusedAtTheLineOfTheEdge` (`PrintMark-Theming-LayerRelativeEdges`): two
  layers above each other give the error `a -> b -> a` at line 6 and a layer below an id that does not exist gives an
  error that names `ghost` at line 7, both `PM0012`.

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
- `ThemingSubsystem_LetterSpacing_BindsFromThemeFilesAndReportsInvalid` (`PrintMark-Theming-LetterSpacing`,
  `-Inheritance`): a theme file binds a letter spacing in ems on the body, in points on a heading, on a contents level,
  on the furniture, and on the caption (the caption states its own spacing here); the contents levels and the table that
  state none follow the body; the key on `code` is one unknown key at its line; there is no later-feature note; and a
  value of 90 on a heading is one `PM0012` error at its line that keeps the built-in look.
- `ThemingSubsystem_LetterSpacing_UnitsBoundariesAndCustomStyle_BindFromThemeFiles` (`PrintMark-Theming-LetterSpacing`):
  points, millimeters, centimeters, inches, and ems of the style (also when the size is written after the spacing) on
  the headings, the furniture, and a custom style, and both ends of the range, -5 and 50 points, are bound without a
  diagnostic.
- `ThemingSubsystem_LetterSpacing_TableAndCaption_FollowTheBodyOrStateTheirOwn`
  (`PrintMark-Theming-LetterSpacing-Inheritance`): a theme without spacing has none on the table and the caption; with a
  body spacing and no key of their own both follow it (also when the table and the caption state only a size); a table
  that states its own spacing keeps it and the caption still follows the body, and a caption that states its own does
  the same for the table.
- `ThemingSubsystem_LetterSpacing_InvalidValues_AreOneErrorWithFileAndLine` (`PrintMark-Theming-LetterSpacing-Invalid`):
  `-5.01pt`, `50.01pt`, `6em` and `-0.6em` of a 10 point style (outside the range once resolved), `5%`, and text are
  each one `PM0012` error with the file and the line of the value, and the style keeps its spacing.
- `ThemingSubsystem_LetterSpacing_OnCodeQuoteListRuleLinkAndInlineCode_IsAnUnknownKey`
  (`PrintMark-Theming-LetterSpacing-Placement`): the key on the six styles is one `PM0013` warning each at its line,
  and no key is a key of a later release.
- `ThemingSubsystem_NumberGap_BindsFromThemeFilesAndReportsInvalid` (`PrintMark-Theming-NumberGap`): a theme file binds
  a list of two gaps for the headings and one for the contents; a theme that states none has none; a gap of `10%` and a
  list with `2em` are `PM0012` errors at their lines.
- `ThemingSubsystem_InlineCodeAndList_BindFromThemeFilesAndReportInvalid` (`PrintMark-Theming-InlineCodeAndListStyle`):
  a theme file binds an inline code size, color, and background (a palette name) and a list line height, a theme that
  states none has the built-in look, and an inline code size together with a scale and a line height of 9 are `PM0012`
  errors at their lines.
- `ThemingSubsystem_InlineCode_Background_ColorNoneAndAbsent_BindOverLayers`
  (`PrintMark-Theming-InlineCodeAndListStyle`): an inline code background that is a color is bound, `none` in a higher
  layer ends it, a layer that writes other keys keeps it, and a theme that states none has no background (the panel that
  the layout paints behind inline code in Markdown content is verified by the layout tests).
- `ThemingSubsystem_RuleContentGap_BindsFromThemeFilesAndReportsInvalid` (`PrintMark-Theming-RuleContentGap`,
  `-Invalid`): a header rule with a gap of zero is bound for its template and for a template that inherits it, a footer
  rule without a gap has none, and a gap of `4em` is a `PM0012` error at its line.
- `ThemingSubsystem_RuleContentGap_LayeredThemes_AbsentZeroAndInvalidRecover` (`PrintMark-Theming-RuleContentGap`,
  `-Invalid`): over a lower layer that writes a gap of 8 points, a layer that writes no gap keeps the 8 points, one that
  writes zero has a gap of zero, and one that writes `-2pt` is one `PM0012` error with the file and line of that layer
  and leaves no gap (the layout default of 3 points applies, not the 8 points of the lower layer, because the layers
  are merged before the values are read); a footer rule that no layer gives a gap has none.
- `ThemingSubsystem_RuleContentGap_OnCellAndRuleLayer_IsAnUnknownKey` (`PrintMark-Theming-RuleContentGap-Placement`):
  the key on the rule of a cell and on a rule layer is one `PM0013` warning each at its line, and the rule of a header
  takes it.
- `ThemingSubsystem_CharacterStyles_BindFromThemeFile_ReadEveryKey` (`PrintMark-Theming-CharacterStyles`): a class that
  states the family, a relative size, bold, italic, the color, the background, the text transform, and the spacing in
  ems, and a class with a size and a spacing in points, are bound with those values; a theme without spans has none.
- `ThemingSubsystem_CharacterStyles_BindInTemplates_AddToAndChangeTheClassesOfTheTheme`
  (`PrintMark-Theming-CharacterStyles-Templates`): a page template adds a class to its own copy of the theme and changes
  one value of a class of the theme (the other values stay), while the theme and the other templates are unchanged.
- `ThemingSubsystem_CharacterStyles_HeaderText_IsSplitIntoSpansBeforeFieldsAreExpanded`
  (`PrintMark-Theming-CharacterStyles-SplitText`): the text of a header cell is cut into a span with its class, the text
  between spans, and a span that holds a field; the field value that holds a span marker stays plain text.
- `ThemingSubsystem_CharacterStyles_ClassCheck_CellsLayersAndSignatoryTexts_ReportUndefinedWithFileAndLine`
  (`PrintMark-Theming-CharacterStyles-ClassCheck`): a defined class in a header cell, a footer cell, a text layer, the
  title of a signatories layer, and the signatory title, group heading, empty text, and row template gives no
  diagnostic; the same eight texts with an undefined class give eight `PM0012` errors, each with the file and the line
  of its text.
- `ThemingSubsystem_CharacterStyles_WrongValues_ArePm0012AndAnUnknownFontIsPm0018`
  (`PrintMark-Theming-CharacterStyles-WrongValues`): a size of 0.5, a color that is not one, a transform that is not
  known, and a spacing of 60 are four `PM0012` errors at their lines, an undefined font family is a `PM0018` error at
  its line, and the class keeps only the valid bold.
- `ThemingSubsystem_CharacterStyles_Background_ColorNoneAndAbsent_ReplaceClearOrKeepThePanel`
  (`PrintMark-Theming-CharacterStyles-Background`): over text with a panel, a class with a color replaces the panel,
  `none` clears it, a class that says nothing keeps it, and a later layer that states a color ends the `none` of a lower
  layer while a later layer that states another key keeps it.
- `ThemingSubsystem_CharacterStyles_LetterSpacing_RangeOfTheStatedValueAndClampOfTheResolvedValue`
  (`PrintMark-Theming-CharacterStyles-LetterSpacing`): -5 and 50 points and -0.5 and 5 em are accepted; -5.1 and 50.1
  points and 5.1 and -0.6 em are four `PM0012` errors at their lines; 5 em of a 20 point span (100 points) is held to 50
  points when applied to text, and -0.5 em of a 40 point span (-20 points) to -5 points.
- `ThemingSubsystem_Spans_MergeAcrossLayersAndStyleAHeaderCell` (`PrintMark-Theming-CharacterStyles-Templates`,
  `-ClassCheck`): two theme layers merge their classes by class and by key (the upper layer changes the color of one
  class and adds another), a header cell that names both is placed with the merged styles, and a class that no layer
  defines is one `PM0012` error at the line of the text in its file.

#### Fidelity Keys

Six keys are verified in the subsystem tests: the drawn connector and the leader spacing of the contents, the row gap of
the stacked signatories, small capitals, and the kept space at the top of a page. Every one of them leaves a theme that
does not write it unchanged, and a theme that restates the defaults binds like one that writes none.

- `ThemingSubsystem_Navigation_TocConnectorLine_BindsFromThemeFilesAndLayers` (`PrintMark-Theming-TocConnectorLine`): a
  theme file binds a connector with `style: line`, a color, a width of 0.75 points, a length of 10 points, and the
  levels `[3, 2]` (kept as 2 and 3) and has an empty glyph; over a base layer that writes a line connector, a higher
  layer that writes only a color changes only the color, one that writes only a width of 2 points changes only the
  width, and one that writes `connector: none` removes it; a theme that says nothing has no connector.
- `ThemingSubsystem_Navigation_TocConnectorLine_InvalidValuesReportFileAndLine` (`PrintMark-Theming-TocConnectorLine`):
  a style of `dashed`, a glyph with the line style, a width with the glyph style, a width of 5.5, a length of 0.5
  points, and a length of `20%` are each one `PM0012` error with the file and the line of the connector and no connector
  is in effect; a glyph written in a higher layer over a line connector, and a line style over a glyph written in a
  lower layer, are one error each at the file and line of the member that does not belong.
- `ThemingSubsystem_Navigation_TocLeader_ScalarAndMapForms_BindFromThemeFilesAndReportInvalid`
  (`PrintMark-Theming-TocLeaderSpacing`): a theme file binds a leader of one character, a map with a glyph and a spacing
  of 1.5 points, and a map with a spacing of zero (the dot stays); a higher layer that writes a spacing changes only the
  spacing; a theme that says nothing has the dot and no spacing; a glyph of two characters, a spacing of 51, `50%`,
  `2em`, and text are each one `PM0012` error at line 4 and leave the dot without spacing; an unknown key of the map is
  one `PM0013` warning and the known keys are read.
- `ThemingSubsystem_RowGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid` (`PrintMark-Theming-StackedRowGap`): no gap
  by default; `6`, `0.5in`, `0`, and `200` are bound; `-1`, `201`, `12em`, `5%`, and text are wrong.
- `ThemingSubsystem_SmallCaps_BindsFromThemeFilesOnEveryAcceptingStyle` (`PrintMark-Theming-SmallCaps`): a theme file
  binds the variant and the size on the body, a heading, a contents title and level, the furniture, a custom style, the
  table, and a character style; the contents levels and the caption that state none follow the body, and a heading that
  states only a size keeps the variant off; a theme that says nothing has no small capitals on any style.
- `ThemingSubsystem_SmallCaps_FontVariant_DefaultLayersAndInvalid` (`PrintMark-Theming-SmallCaps`): normal by default;
  `small-caps` and `normal` are bound; `capitals`, `3`, a list, and `all-small-caps` are wrong.
- `ThemingSubsystem_SmallCaps_SmallCapsSize_PercentOrEmWithRange_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SmallCaps`): 80 percent by default; `70%`, `0.9em`, `50%`, `100%`, `1em`, and `0.5em` are bound;
  `49%`, `101%`, `0.4em`, `1.1em`, `12pt`, `0.8`, text, and a list are wrong.
- `ThemingSubsystem_SmallCaps_OnCodeQuoteListRuleLinkAndInlineCode_IsAnUnknownKey` (`PrintMark-Theming-SmallCaps`): the
  key on the six styles is one `PM0013` warning each at its line, with the code style and the inline code style
  unchanged.
- `ThemingSubsystem_SmallCaps_TableCaptionAndTemplateStyles_FollowTheBodyOrStateTheirOwn`
  (`PrintMark-Theming-SmallCaps`): the table and the caption follow the body (the variant and the size), a table that
  says `normal` keeps the caption on the body, a caption that states a size keeps the variant of the body, a page
  template changes the variant of its own body, a heading, a custom style, and a class of its own copy of the theme
  while the theme and the other templates are unchanged, and a wrong variant in a template is one `PM0012` error at its
  line.
- `ThemingSubsystem_SmallCaps_CharacterStyles_BindFromThemeFilesAndReportInvalid` (`PrintMark-Theming-SmallCaps`): a
  class with the variant and a size of 85%, a class that says `normal` (reset), and a class with only a size are bound;
  a size of 5em is one `PM0012` error at its line and the class keeps its other values.
- `ThemingSubsystem_KeepSpaceAtTop_BindsOnBlockStylesAndTemplates_CaptionRefusesIt`
  (`PrintMark-Theming-KeepSpaceAtTop`): a theme file binds the setting on the first heading (with its space before), a
  custom style, and in a page template (which takes the setting of the theme for what it does not state), the contents
  title follows the first heading, the caption key is one `PM0013` warning at its line and is not applied, and a value
  of `perhaps` is one `PM0012` error at its line.
- `ThemingSubsystem_KeepSpaceAtTop_DefaultLayersAndInvalid` (`PrintMark-Theming-KeepSpaceAtTop`): off by default; `true`
  and `false` are bound; `maybe`, `2`, and a list are wrong.
- `ThemingSubsystem_FidelityKeys_RestatedDefaults_EqualTheThemeWithoutThem` (all five): a theme that writes a leader map
  with only the dot, a row gap of zero, the variant normal with the size 80% (also in ems), and no kept space, on the
  body, a heading, the contents title, the table, the caption, and in a page template, binds to the navigation,
  signatories, body, headings, table, caption, contents styles, and template styles of a theme that writes none of them,
  without a diagnostic.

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
- `ThemingSubsystem_SignatoryLayout_RowStyleDateLineDropAndTokenLengths_BindTogether`
  (`PrintMark-Theming-SignatoryLayout-Rows`): a stacked theme with a row style of `h3`, a date line of 2 centimeters, a
  signature line of 90 points, a drop of 2 millimeters, a length of 3 centimeters, and a signatories layer with a line
  of 30 millimeters binds without a diagnostic and has those values.

Every option of the signatories is verified in the same four ways, in one scenario for each option: a theme that says
nothing has the default, each accepted value is bound without a diagnostic, a higher theme layer wins over a lower one
and a layer that does not write the option keeps the lower value, and each wrong value is one `PM0012` error with the
file and the line of the layer that wrote it, after which the default applies (also over a lower layer that wrote a
valid value, because the layers are merged before the values are read).

- `ThemingSubsystem_SignatoryLayout_TableOrStacked_DefaultLayersAndInvalid` (`PrintMark-Theming-SignatoryLayout`):
  `layout` is a table by default, `stacked` and `table` are bound; `columns` and `5` are wrong.
- `ThemingSubsystem_SignatoryRows_TemplatesAndLineTokens_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-Rows`): the four built-in rows by default; lists of two rows with a token of 44
  characters, 2 centimeters, 90 points, or 1 inch are bound; an empty list, nine rows, an empty row, a token of `0ch`,
  `50%`, and `3000pt` are wrong.
- `ThemingSubsystem_SignatoryRowStyle_StyleName_DefaultLayersAndInvalid` (`PrintMark-Theming-SignatoryLayout-RowStyle`):
  `body` by default, `h3` and `furn` are bound; a list and a map are wrong.
- `ThemingSubsystem_SignerGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-SignerGap`): 14 points by default; `0.5in`, `0`, and `200` are bound; `-1`, `201`,
  `12em`, and `5%` are wrong.
- `ThemingSubsystem_SignatoryLineStyle_RuleOrUnderscore_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-LineStyle`): `rule` by default; `underscore` and `rule` are bound; `dashed` and
  `5` are wrong.
- `ThemingSubsystem_SignatoryLineLength_AbsoluteLengthWithRange_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-LineLength`): 160 points by default; `5cm`, `120`, and `2000pt` are bound; `0`,
  `2001pt`, `50%`, and `2em` are wrong.
- `ThemingSubsystem_SignatoryLineDrop_AbsoluteLengthWithRange_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-LineDrop`): 1.5 points by default; `2mm`, `0`, and `20` are bound; `-1`, `21`,
  `50%`, and `1em` are wrong.
- `ThemingSubsystem_SignatoryEmptyTextAlign_LeftCenterRight_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-EmptyTextAlign`): no alignment of its own by default; `center` and `right` are
  bound; `middle` and `5` are wrong.
- `ThemingSubsystem_SignatoryEmptyTextInset_OneLengthOrBothSides_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-EmptyTextInset`): zero on both sides by default; `8`, `{left: 4, right: 2}`, and
  `{left: 4}` (the right side is zero) are bound; `-4`, `401`, `5%`, `2em`, and a left side of `5%` are wrong.
- `ThemingSubsystem_SignatoryEmptyTextColumns_FirstAndLastColumn_DefaultLayersAndInvalid`
  (`PrintMark-Theming-SignatoryLayout-EmptyTextColumns`): the whole width by default; `[name, role]` and
  `[role, company]` are bound; one name, three names, and an empty list are wrong.
- `ThemingSubsystem_SignatoryLayout_UnknownKeyUnderLineOrEmptyText_IsAWarning`
  (`PrintMark-Theming-SignatoryLayout-UnknownKey`): a `weight` under `line` and a `gap` under `empty-text` are two
  `PM0013` warnings at their lines, and the length and the alignment next to them are bound.
- `ThemingSubsystem_SignatoryLayer_LayoutAndRows_OverrideTheThemeAndReportInvalid`
  (`PrintMark-Theming-SignatoryLayout-Layer`): a signatories layer of a cover that states a table layout and a row with
  a class that its template defines binds those values over a stacked theme, and a layer that says nothing has none (the
  theme applies); a layer with a layout of `rows`, a token of `0ch`, an empty row, and an undefined class gives four
  errors at the lines of the layer.
- `PrintMark-Theming-SignatoryGroupHeadings` has no test of its own: it is proved by the tests of its children, the
  `ThemeBinder` unit (`PrintMark-ThemeBinder-SignatoryGroupHeadings`: `group-headings` and `show-heading` default, bind,
  layer, and are a `PM0012` error with the file and line when they are not booleans) and the `Theme` unit
  (`PrintMark-Theme-SignatoryGroupHeadings`: the default, the choice of the group, and equality).
- `PrintMark-Theming-SignatoryRowWidths` has no test of its own: it is proved by the tests of its children, the `Theme`
  unit (`PrintMark-Theme-SignatoryRowWidth`: every unit of a width, the malformed widths, and the gap) and the
  `FieldTemplate` unit (`PrintMark-FieldTemplate-Widths`: the width cut off the name, the opt-in, and the groups).
- `PrintMark-Theming-SignatoryRowAlign` has no test of its own: it is proved by the tests of its children, the `Theme`
  unit (`PrintMark-Theme-SignatoryRowAlign`: the three words, no word as left, and the problem for any other) and the
  `FieldTemplate` unit (`PrintMark-FieldTemplate-WidthAlign`: the alignment cut off the name and kept as text).
- `PrintMark-Theming-PartTitleStyles` has no test of its own: it is proved by the tests of its children, the
  `ThemeBinder` unit (`PrintMark-ThemeBinder-PartTitleStyles`: the five styles bind, each starts from the one it falls
  back to, an unknown key is `PM0013`, a page template has its own) and the `Theme` unit
  (`PrintMark-Theme-PartTitleStyles`: the chain of every title, and equality).
- `PrintMark-Theming-TableAlignment` has no test of its own: it is proved by the tests of its children, the
  `ThemeBinder` unit (`PrintMark-ThemeBinder-TableAlignment`: the words bind for both keys, another word is `PM0012`,
  the page template scope, and the unset column alignments) and the `Theme` unit (`PrintMark-Theme-TableAlignment`:
  equality and the unset alignment of a generated column).
- `PrintMark-Theming-HeadingNumberSuffix` has no test of its own: it is proved by the tests of its children, the
  `ThemeBinder` unit (`PrintMark-ThemeBinder-HeadingNumberSuffix`: the list binds, a shorter list and a deeper level, a
  wrong shape is `PM0012`, a later layer replaces the list) and the `PageTemplate` unit
  (`PrintMark-PageTemplate-HeadingNumberSuffix`: the texts of a level, the copy, the equality, and the limit of six).
- `ThemingSubsystem_SignatoryContinuation_Keys_LayerOverridesThemeAndReportInvalid`
  (`PrintMark-Theming-SignatoryContinuation`): the default style has the marker `(continued)` and no continuation
  template, a theme with a marker and a template binds them, a layer with its own template and title binds those while a
  layer that says nothing has none, and a marker that is a list and a template that is a map are two errors at their
  lines.
- `ThemingSubsystem_SignatoryContinuation_BoxKeys_AreReadDefaultAndReportInvalid`
  (`PrintMark-Theming-SignatoryContinuationBox`): of three layers of a theme file, one that writes neither key has no
  border of its own for its continuation pages and the title inside, one with `continuation-border: none` and
  `continuation-title-position: above` has a border without a color and the title above, and one with a map has its
  color and width of 1.5 points; a number for `continuation-border` and `below` for the position are two errors at their
  line of the project theme file.
- `ThemingSubsystem_SignatoryEmptyRows_ThemeAndLayer_AreReadAndInvalidReported` (`PrintMark-Theming-SignatoryEmptyRows`):
  a theme with `empty-rows` in its `signatories` and a layer with its own list has both lists (the layer's own for the
  layer), a layer that says nothing has none (the theme's applies at layout), and an empty list in a layer is one error
  at its line of the project theme file.

#### Markdown Styles

- `ThemingSubsystem_MarkdownStyles_BindFromAThemeFileAndStyleTheDocument` (`PrintMark-Theming-MarkdownStyles`): a theme
  file that states the color and italic of the terms, the indent of the definitions, the done box and its color, and the
  scale of scripts binds without a report, and the paginated document shows the term in that color and style, the
  definition at that indent (where the built-in theme indents it less), the box and its color, and the script at that
  size.

#### Footnotes

- `ThemingSubsystem_Footnotes_BindFromAThemeFileAndStyleTheDocument` (`PrintMark-Theming-Footnotes`): a theme file that
  states the size and color of the reference, the size of the notes, the label with a dot, and the rule binds without a
  report, the paginated document shows the number at that size and color, the note and its label at that size, and the
  rule with that color, width, and thickness; and a file with a cap out of range and a label without `{n}` gives two
  errors and the default style.

#### Break tokens

- `ThemingSubsystem_BreakTokens_BindFromAThemeFileAndDecideTheBreakingOfTheDocument` (`PrintMark-Theming-BreakTokens`):
  a theme that switches the table and the inline code off lays a trace matrix out with whole names and the report of
  narrow columns, the built-in theme breaks the names at their natural points without the report (at least four
  fragments), a paragraph with a token of 150 characters has none by default and breaks with the typography switch on.

#### Appendix numbering

- `ThemingSubsystem_Appendices_ThemeKeys_ReachTheLabelsOfTheLayout` (`PrintMark-Theming-AppendixNumbering`, in
  `Theming/ThemingSubsystemTests.Appendices.cs`): a theme text with `format: "{1}-{2}"` and an `appendix` map with the
  prefix `Annex ` and small letters is bound without a report, and the outline of a document with an appendix heading is
  "1 Intro", "1-1 Part", "Annex a Limits", "a-1 Channel".

#### Cross-reference style

- `ThemingSubsystem_CrossReferences_ThemeKeys_ReachTheTextOfTheLayout` (`PrintMark-Theming-CrossReferenceStyle`, in
  `Theming/ThemingSubsystemTests.CrossReferences.cs`) and `BlockLayouter_CrossReferences_FollowTheStyleOfTheTheme` (in
  `Theming/CrossReferenceStyleTests.cs`): a theme text with a table prefix of "Tab.", the delimiter `&`, no ranges, and
  the page template `{reference}, p. {page}` is bound without a report and the layout writes "See Tabs. 1 & 2 and Tab. 2,
  p. 1."; with words, a delimiter, and a color the text is "See Charts 1 / 2 and Figure ??." and the numbers have the
  color.
