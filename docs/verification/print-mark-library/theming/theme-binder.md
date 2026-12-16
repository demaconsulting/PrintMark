### ThemeBinder Verification

This document describes the unit-level verification strategy for the `ThemeBinder` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeBinderTests.cs` and `Theming/SignatoryThemeTests.cs` (the
signatories and revisions sections). Each test writes a small theme as YAML text, builds the tree with `ThemeLayers`
(read and layered over the built-in tree, as a project theme file is), binds it, and asserts on the typed values and on
the diagnostics: their severity, code, message, source, and line. `ThemeLayers`, `BuiltInTheme`, `Theme`,
`PageTemplate`, `FontLibrary`, and the typed binder of `YamlReader` are documented dependencies and are used for real.
Nothing is mocked. A value that the tree does not mention is compared with the built-in theme, so that a key that
changes more than it names is caught.

#### Test Environment

No setup beyond the standard test runner. The tests need no files: theme text is read from strings.

#### Acceptance Criteria

All scenarios below pass on every target framework. A tree that gives a theme other than the built-in look when it says
nothing, a value that is not bound or that changes a value that was not named, a wrong value that is accepted or that
is reported without its source and line or that does not keep the built-in value, an unknown key that is not reported
with the closest key, a free-form key that is reported, a key of a later release that is an error or that is not
ignored, a known key that is lost because another key is unknown, an inheritance cycle or an unknown parent that is not
reported, or a problem of an inherited template that is reported once for each template that inherits it, a constant
that is bound wrongly (not flattened, not kept as text), a bad constant name or a constants section that is not a map
and is not reported with its file and line, or an alignment that does not follow the precedence of cell, row, `all`,
and header or footer, or a bad alignment that is not reported, is a failure.

#### Test Scenarios

- `ThemeBinder_Bind_EmptyTree_ReturnsTheBuiltInLook`: an empty tree gives no diagnostic and a theme equal to the
  built-in theme for Letter, with no page templates.
- `ThemeBinder_Bind_Styles_OverrideOnlyWhatTheyName`: body, level 2 heading, code, quotation, list, rule, link, and
  running text styles change the values they name (the family given in another case becomes the bundled name, inline
  code follows the family of code) and nothing else.
- `ThemeBinder_Bind_CustomHeadingAndTocStyles_AreBound`: a custom style is found by name, headings can start a page, a
  right-hand page, or a left-hand page, and the contents title and level styles apply on the default that follows the
  headings and the body.
- `ThemeBinder_Bind_BadStyleValues_AreErrorsAndKeepBuiltInValues`: a missing palette color, a size that is not a number,
  an unknown family, an unknown start, an unknown alignment, and a size out of range are six errors with source and
  line, and the body and the first heading keep their built-in values.
- `ThemeBinder_Bind_WrongShape_IsErrorAndIgnored`: a text for a section, a list for the palette, and a text for a style
  are three errors that say a map is needed, and the built-in values stay.
- `ThemeBinder_Bind_Palette_NamesColorsAndReportsBadOnes`: a palette color can be used by name, a badly written palette
  color and an undefined name are two errors, and the color that was named wrongly keeps its value.
- `ThemeBinder_Bind_Fonts_DefineFamiliesAndReportUnknownOnes`: a defined family has its faces and is used by a style, a
  family without a regular face and an unknown family are two errors, and the style keeps its family.
- `ThemeBinder_Bind_TypographyAndHeadingNumbers_AreBound`: the four switches, the numbering format and depth are bound,
  and justified typography justifies the body.
- `ThemeBinder_Bind_BadTypographyValues_AreErrorsAndDefaultsKept`: counts out of range, a switch that is not true or
  false, and a depth that is too deep are four errors and the defaults stay.
- `ThemeBinder_Bind_TableAndCaptionStyles_AreBound`: every key of the table style and of the caption style is bound.
- `ThemeBinder_Bind_BadTableValues_AreErrorsAndDefaultsKept`: a border kind (the message names horizontal, grid, box,
  vertical, and none), a width, a padding, a caption position, and
  a color that are wrong are five errors, the table style is the default that follows the body, and a theme without a
  table style has none.
- `ThemeBinder_Bind_FigureStyle_IsBound`: every key of the figure style is bound.
- `ThemeBinder_Bind_BadFigureValues_AreErrorsAndDefaultsKept`: an alignment, a height over the page, a low resolution,
  and a caption position that are wrong are four errors and the default figure style stays.
- `ThemeBinder_Bind_NavigationSection_IsBound`: bookmarks and table of contents values are bound.
- `ThemeBinder_Bind_BadNavigationValues_AreReportedAndDefaultsKept`: depths out of range, a switch that is not true or
  false, a two-character leader, and a large indent are six errors, an unknown key is a warning, and the default
  navigation style stays.
- `ThemeBinder_Bind_CodeTokens_OverrideColorsAndKeepTheRest`: two token colors, the highlight fill, and the line number
  color are bound, other tokens keep the default palette, and a misspelled token kind is a warning with a suggestion.
- `ThemeBinder_Bind_Admonitions_ChangeAndAddStylesByName`: a known kind changes only what is named, a new name in any
  case is added in lower case, other kinds are unchanged, and a bad color is an error and an unknown key a warning.
- `ThemeBinder_Bind_NoSignatoriesOrRevisions_GivesDefaultStyles`: a theme without the sections has the default
  signatory and revision styles.
- `ThemeBinder_Bind_SignatoriesAndRevisionsSections_BindsAllKeys`: a full custom signatories section (groups, columns
  with order, headers, weights, and alignment, the line, anchors, signature fields) and a revisions section are bound.
- `ThemeBinder_Bind_BadSignatoryAndRevisionValues_AreReportedAndDefaultsKept`: values that are not numbers or colors, a
  group id used twice or missing, a column without a field, and a switch that is not true or false are reported, an
  unknown key is a warning, and the defaults stay.
- `ThemeBinder_Bind_UnknownKeyOfAnEarlierLayer_NamesItsOwnFile`: an unknown section of the first of two layered theme
  files is one warning with the name of the first file and its line, and the valid key of the second file applies.
- `ThemeBinder_Bind_Defaults_NameTheTemplatesOfParts`: the templates of the content, cover, table of contents, back
  cover, and blank pages are bound, and a theme that names none has the built-in ones.
- `ThemeBinder_Bind_DefaultTemplate_SetsThePageAndFurnitureDistances`: the page size and margins of the default template
  are the page of the theme, the header and footer distances are those of the template, and the other templates inherit
  the page size.
- `ThemeBinder_Bind_Templates_InheritAndReportUnknownParent`: a template changes one margin and inherits the rest and
  the footer, and a template that inherits one that does not exist is an error that names it.
- `ThemeBinder_Bind_TemplateCycleAndNonMap_AreErrors`: templates that inherit each other are a cycle error and are not
  bound, and a template that is a number is an error.
- `ThemeBinder_Bind_ProblemInInheritedTemplate_IsReportedOnce`: a bad margin of the default template, which all other
  templates inherit, is one error, and the margin keeps its default.
- `ThemeBinder_Bind_NegativeMargin_IsErrorAndKeepsTheDefaultMargin`: a negative margin in points, inches, or percent,
  as the single value or for one side, is one error that says it must not be negative, and every margin keeps one inch.
- `ThemeBinder_Bind_NegativeMarginAmongOthers_KeepsTheValidOnes`: two negative margins are two errors, and the valid
  margin of the same template applies.
- `ThemeBinder_Bind_InheritsOfWrongShape_IsErrorAndKeepsTheDefaultBaseline`: an inherits value that is a list or a map
  is one error, and the template keeps its own margin and the header, footer, and margins of the default template.
- `ThemeBinder_Bind_ContentNone_MarksTheTemplateAsWithoutFlowingContent`: `content: none` is a template without flowing
  content, and a template that gives a vertical alignment or says nothing has flowing content.
- `ThemeBinder_Bind_TocStylesAddedAfterCopy_AreInTheResult`: the style of the table of contents that the binder adds
  after the theme copied the styles is in the bound theme.
- `ThemeBinder_Bind_UnknownKeys_AreWarningsWithSuggestionAndOthersApply`: a section and a style key that are close to
  known ones are two warnings with source, line, and the suggestion, a key with the prefix `x-` is not reported, and the
  known keys of the theme apply.
- `ThemeBinder_Bind_KeysOfLaterReleases_AreWarningsAndIgnored`: two style keys of later releases are two warnings with
  the later-feature code and no error, and the supported key applies.
- `ThemeBinder_Bind_Constants_NestedMapsAndListsFlatten`: scalars are kept as written text (a number and a quoted
  decimal), a nested map and a list are flattened to dotted names, `none` for one constant is an empty text, a quoted
  `none` is the text, and a map that is a name of its own is not a constant.
- `ThemeBinder_Bind_ConstantsNone_ClearsOrEmpties`: `constants: none` in a theme gives no constants, also over the
  constants of a lower layer, without a diagnostic, while the lower layer alone keeps its constants.
- `ThemeBinder_Bind_ConstantsInvalid_ReportPm0012WithFileAndLine`: a constants key that is a text or a list, a name with
  a dot, a space, or a leading hyphen, and a bad name inside a nested map are each one `PM0012` error with the file and
  line of the node, the entry is left out, and the valid constants next to it are bound.
- `ThemeBinder_Bind_CellValign_PrecedenceCellRowAllSetLevel`: an alignment on the footer, on `all`, on `odd`, and on a
  cell resolves as cell over row over `all` over the footer, a cell and a row without an alignment have none (so top
  applies).
- `ThemeBinder_Bind_BadValign_ReportsPm0012`: a value other than `top`, `middle`, or `bottom`, on a cell or a row, is
  one `PM0012` error and counts as top.
- `ThemeBinder_Bind_RuleOffset_RangeAndUnits`: an offset of `10pt` on the rule of a header, `0.1in` and `2mm` on the
  rule of a cell are bound in points, a rule without an offset has none, `-1pt`, `201pt`, `5%`, `1em`, and `wide` are
  each one `PM0012` error at line 2 with the file and leave the offset unset, and a rule layer with an `offset` key is
  an unknown key.
- `ThemeBinder_Bind_Inset_SingleOrMapAndNegative`: `inset: 12pt` is 12 on both sides, a map gives its own sides with a
  missing side zero and accepts negative values and the units of a length, a header without an inset has none, the
  values `5%`, `2em`, `201pt`, `-300pt`, and `wide` are each one `PM0012` error, and a map with a bad side and an
  unknown side reports both and keeps the good side.
- `ThemeBinder_Bind_CellAlign_LeftCenterRightAndInvalid`: `left`, `center`, and `right` on a cell are bound, a cell
  without one has none, and `justify` and `middle` are each one `PM0012` error and leave the alignment unset.
- `ThemeBinder_Bind_InheritKeyword_ReplacesBuiltInNone`: a cover that inherits a body and says `header: inherit` has the
  header of the body and, without the word, no footer; a contents template with both words has both; a template that
  says `header: none` keeps none while it inherits the footer; and a cover that inherits the body without the words
  keeps the none of the built-in cover.
- `ThemeBinder_Bind_InheritKeyword_WithoutParent_Reports`: `header: inherit` on the default template is one `PM0012`
  error with the file and line, gives no header, and `footer: inherit` on a template whose parent is not defined reports
  the word as well as the unknown template.
- `ThemeBinder_Bind_InheritKeyword_ParentWithoutThatSlot_Reports`: a cover that inherits a body with a header and
  `footer: none` resolves `header: inherit` and has the header, while `footer: inherit` is one `PM0012` error at its
  line and gives no footer; a contents template whose parent says `header: none` and says `header: inherit` is one
  error at its line and has no header.
- `ThemeBinder_Bind_InheritKeyword_ParentWithoutKey_Reports`: a cover that inherits a default template without a header
  key and says `header: inherit` is one `PM0012` error at its line (the word is kept for the binding of the header and
  reported, not dropped) and has no header.
- `ThemeBinder_Bind_TocPageNumbersAndConnector_ReadValues`: a connector with a glyph, a color, and the levels
  `[4, 2, 4]` is bound with the levels 2 and 4; a single level, `all`, and no levels give 3, 1 to 6, and 2 to 6, with no
  color when none is written; `page-numbers: false` is bound, and a theme that writes none keeps the built-in contents
  style.
- `ThemeBinder_Bind_TocPageNumbersAndConnector_InvalidValues_Report`: for `page-numbers: yes`, a connector without a
  glyph, with an empty glyph, with a glyph of two characters, with a space as glyph, with the levels 0 or 7 or the word
  `first`, with a color that is not one, and a connector that is not a map, there is one `PM0012` error with the file
  and line that names the key, and the page numbers stay on and no connector is bound.
- `ThemeBinder_Bind_TocConnector_EmptyLevels_ReportsAndKeepsConnector`: `levels: []` is one `PM0012` error at the line
  of the key naming `levels` and no connector is bound, while the single level 1 stays valid.
- `ThemeBinder_Bind_TocConnector_SeveralWrongMembers_ReportEachOne`: a connector with a glyph of two characters, a color
  that is not one, and a wrong level gives three `PM0012` errors at three lines (one for each member) and no connector.
- `ThemeBinder_Bind_TocLevelIndent_ReadsOffsetAndRejectsBadValues`: the indents 0, 12.5, and 400 of `toc-1` to `toc-3`
  are bound, -1 and a word are two `PM0012` errors at their lines that leave no indent, a level that does not write one
  has none, and `indent` on `toc-title` and on `h2` is an unknown key at its line.
- `ThemeBinder_Bind_TocIndent_Boundaries_LevelAllows400AndStepAllows200`: 0 and 400 of a level style and 200 of
  `navigation.toc.indent` are bound without a diagnostic; 400.5 of a level (message "0 to 400") and 201 of the step
  (message "0 to 200") are `PM0012` errors at their lines that leave the built-in value.
- `ThemeBinder_Bind_TextTransform_ReadsValuesAndReportsInvalid`: `uppercase` and `lowercase` are bound on the body, a
  heading, a custom style, and the table, `none` on the caption, a heading that writes none has none, and `capitalize`
  and a number are two `PM0012` errors at their lines that keep the value in effect, with no later-feature note.
- `ThemeBinder_Bind_TextTransform_OnBodyOnly_TableAndCaptionFollowTheBody`: a theme that states a transform on the body
  only gives the table and caption styles that transform, a table or caption style that states another key keeps it,
  and a table style that states `none` has none while the caption still follows the body.
- `ThemeBinder_Bind_TextTransform_OnStylesThatNeverChangeText_IsUnknownKey`: the key on the code, quote, list, rule, and
  link styles is an unknown key at its line each and changes nothing, and `letter-spacing` on the body is the one
  later-feature note.
- `ThemeBinder_Bind_TableOptions_ReadValues`: `borders: vertical`, a frame color named from the palette,
  `valign: bottom`, `stripe-start: odd`, and `width: 62.5%` are bound (the width as 0.625 of the content width with a
  full width table), `width: 50%` with another mode keeps both, `100%` is the full width, and a style that writes no
  frame color has none (the frame follows the lines).
- `ThemeBinder_Bind_TablePadding_OneTwoOrFourValues_ArePerSide`: a padding of `4`, of `[2, 6]`, of the text `1 2 3 4`,
  of the list `[1, 2, 3, 4]`, and of `[3, 5, 3, 5]` is read into the four sides, and only the two sides that differ keep
  a padding of their own (a symmetric padding is the vertical and horizontal padding of the style).
- `ThemeBinder_Bind_TableOptions_InvalidValues_ReportAndKeepDefaults`: a padding of three or five numbers, a map, a
  number beyond 100, `NaN`, or an infinity (in a list, in text, or alone), a width of 0%, 101%, or `5em`, a `valign` of
  `center`, a `stripe-start` of `first`, and a frame
  color `blue` each give one `PM0012` error at the line of the value that names the key, and the built-in table style
  stays.
