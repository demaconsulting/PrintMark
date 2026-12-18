### ThemeBinder Verification

This document describes the unit-level verification strategy for the `ThemeBinder` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeBinderTests.cs` and `Theming/SignatoryThemeTests.cs` (the
signatories and revisions sections), and, for the table of the keys that a theme file accepts, in
`Theming/ThemeKeysTests.cs`. Each test writes a small theme as YAML text, builds the tree with `ThemeLayers`
(read and layered over the built-in tree, as a project theme file is), binds it, and asserts on the typed values and on
the diagnostics: their severity, code, message, source, and line. The tests of the options of the signatories share one
check (`Theming/SignatoryOptionChecks.cs`) that proves, for one option, the default, the accepted values, the precedence
of theme layers, and the recovery from each wrong value with its file and line. `ThemeLayers`, `BuiltInTheme`, `Theme`,
`PageTemplate`, `FontLibrary`, and the typed binder of `YamlReader` are documented dependencies and are used for real.
Nothing is mocked. A value that the tree does not mention is compared with the built-in theme, so that a key that
changes more than it names is caught.

The tests of the key table (`Theming/ThemeKeysTests.cs`) do not name keys by hand. For each set of the table they write
a theme that has every key of the set at its place, each with a value of no importance, plus one made-up key, bind it
without the built-in layer, and read only the unknown-key warnings (`PM0013`): the made-up key must be the one key that
is reported, and no key of the set may be. A place that has alternatives (the root and a page template for `styles`,
header and footer, each kind of row, cell, and layer) is probed in each of its forms. The open set of style names is
probed the other way round (nothing is reported, because any other name is a custom style), and two parents are given
the entry that the binder needs before it reads the set at all (a background needs an `image` before its `focus` is
read, and an image layer needs a `src`). Negative controls feed the same probe a set with a key that the binder does
not accept, a set at a place that the binder never reads, and a closed set that claims to be open, and expect each to be
reported, so that a probe that cannot fail would be found. A key that the binder accepts but the table lacks cannot be
found by probing (the binder reads its keys from the table, so such a key would be reported as unknown at once), and the
same is true of a place that is in neither; that is why every check of the binder goes through the table.

#### Test Environment

No setup beyond the standard test runner. The tests need no files: theme text is read from strings.

#### Acceptance Criteria

All scenarios below pass on every target framework. A tree that gives a theme other than the built-in look when it says
nothing, a value that is not bound or that changes a value that was not named, a wrong value that is accepted or that is
reported without its source and line or that does not keep the built-in value, an unknown key that is not reported with
the closest key, a free-form key that is reported, a key of a later release that is an error or that is not ignored, a
known key that is lost because another key is unknown, an inheritance cycle or an unknown parent that is not reported,
or a problem of an inherited template that is reported once for each template that inherits it, a class that a text
names and that is not defined that is not reported once for each text (also for two texts on one line), a signatory
option or a rule gap, drawn connector, leader, row gap, small capitals, or kept-space key whose default, accepted
values, layer precedence, or recovery from a wrong value (one error with its file and line, and the default in effect)
differ from the requirement, a character style whose background does not tell a color, `none`, and nothing apart or
whose unknown font is not `PM0018`, a constant that is bound wrongly (not flattened, not kept as text), a bad constant
name or a constants section that is not a map and is not reported with its file and line, or an alignment that does not
follow the precedence of cell, row, `all`, and header or footer, or a bad alignment that is not reported, is a failure.
A key of the table that the binder reports as unknown at its place, a made-up key that is not reported at a place that
the table lists, a set that the table defines and does not list, a place or a key that is listed twice, or a probe that
does not report a doctored set, is a failure too.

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
- `ThemeKeys_Table_EveryKeyIsAcceptedAndABogusKeyIsReportedAtEveryPlace` (`PrintMark-ThemeBinder-UnknownKeys`): at every
  form of the place of every set of the key table, a theme with all the keys of the set and a made-up key is bound; the
  made-up key is the only unknown key reported, no key of the set is, and the set of style names reports none.
- `ThemeKeys_Table_DetectsADoctoredSet` (`PrintMark-ThemeBinder-UnknownKeys`): the same probe reports a set with an
  extra key as listed but not accepted, a set at a place that is not read as not reached, and a closed set that says it
  is open, and reports nothing for the real set.
- `ThemeKeys_All_ContainsEveryStaticSetOfTheTable` (`PrintMark-ThemeBinder-UnknownKeys`): every set that the key table
  defines is in its list (so that it is probed), no place and kind is listed twice, and no set repeats a key.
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
  link styles is an unknown key at its line each and changes nothing, and `letter-spacing` on the body is bound and
  is no later-feature note.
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
- `ThemeBinder_Bind_LetterSpacing_UnitsEmAndInheritance` (`PrintMark-ThemeBinder-LetterSpacing`): a plain number, `pt`,
  `mm`, `in`, and `em` (of the size of the style that writes it, whatever the order of its keys) bind as points on the
  body, headings, a custom style, and the furniture; a style without the key keeps 0; the contents levels, the table,
  and the caption follow the body; and nothing is reported.
- `ThemeBinder_Bind_LetterSpacing_InvalidValues_ReportPm0012WithFileAndLine`: `5%`, `wide`, `51`, `-5.5pt`, and a list
  are each one `PM0012` error at the line of the value that names the key, with no other diagnostic, and the spacing of
  the style and of the body stay.
- `ThemeBinder_Bind_LetterSpacing_OnCodeQuoteListRuleLinkAndInlineCode_IsUnknownKey`: the key on those six styles is an
  unknown key at its line (and the code style has none), and on the table and the caption it is bound.
- `ThemeBinder_Bind_HeadingNumbersGap_ScalarListAndInvalid` (`PrintMark-ThemeBinder-HeadingNumberGap`): `30`, a list of
  four lengths in points, inches, and millimeters (the last serving the deeper levels), and `0` bind; the key stays
  unset when it is not written; `50%`, `2em`, `-3`, `201`, `wide`, an empty list, and a list of seven are each one
  `PM0012` error at the line of the value and leave no gap; a list with two wrong members reports both.
- `ThemeBinder_Bind_TocNumberGap_ScalarListAndInvalid` (`PrintMark-ThemeBinder-TocNumberGap`): a length and a list bind,
  the key stays unset when it is not written, and `10%`, `1.5em`, `-1`, `500`, text, and an empty list are each one
  `PM0012` error at the line of the value with the gap unset.
- `ThemeBinder_Bind_TocConnectorLine_ReadsStyleWidthLengthAndDefaults` (`PrintMark-ThemeBinder-TocConnectorLine` and
  `-Size`):
  `style: line` with a color, a width of 1 point, a length of 8 points, and the levels `[3, 2]` binds as a line
  connector with an empty glyph and the levels 2 and 3; `style: line` alone has the width 0.5 and no length; `0.5mm` and
  `0.25in` bind in points; the ends 0.1 and 5 (width) and 1 and 100 (length) bind; and `style: glyph` written out is
  equal to the connector of a map without a style (the glyph style with the width 0.5 and no length).
- `ThemeBinder_Bind_TocConnectorLine_InvalidValues_ReportPm0012WithFileAndLine`
  (`PrintMark-ThemeBinder-TocConnectorLine-Invalid` and `-Fallback`): a style of `other` (with and without a glyph,
  message "'style' of a connector must be glyph or line."), a style that is a list, `style: glyph` without a glyph, a
  glyph with `style: line`, a width and a length with the glyph style, a width of 0.09 and 5.1, a length of 0.9 and 101,
  a width and a length of `50%` and `1em` (message "must be an absolute length"), a width that is text, a color that is
  not one, and a level of 7 are each one `PM0012` error at the line of the connector with no connector bound.
- `ThemeBinder_Bind_TocConnectorLine_SeveralWrongMembers_ReportEachOne`
  (`PrintMark-ThemeBinder-TocConnectorLine-Invalid` and `-Fallback`): a line connector with a glyph, a width of 9, and a
  length of 0 gives three `PM0012` errors at three lines (one for each member) and no connector.
- `ThemeBinder_Bind_TocLeader_ScalarAndMapForms_ReadGlyphAndSpacing` (`PrintMark-ThemeBinder-TocLeader` and
  `-TocLeader-Spacing`): a theme that
  says nothing has the dot and no spacing; one character, a space (none), a map with a glyph and a spacing of 2 points,
  a map with a spacing of 0 (the dot), a map with only a glyph (no spacing), 50 points, `0.1in`, and `3mm` bind; a
  character in a higher layer replaces the map of a lower layer, so the spacing is the default again.
- `ThemeBinder_Bind_TocLeader_InvalidValues_ReportPm0012WithFileAndLine` (`PrintMark-ThemeBinder-TocLeader-Glyph`,
  `-Spacing`, and `-Invalid`): a glyph of two characters or empty (in or outside a map), a glyph of two characters
  outside the basic plane, a no-break space, an ideographic space, a zero-width space, a soft hyphen, a line separator,
  a bell, a tab, a private-use character, an unassigned character, a tag character, two plain spaces, a list, and a
  spacing of 51, -1, `50%`, `2em`, text, and a list are each one `PM0012` error at the line of the value; a wrong glyph
  keeps the dot, a wrong spacing keeps the glyph that was written and no spacing.
- `ThemeBinder_Bind_TocLeader_SupplementaryCharacter_IsOneCharacterAndAccepted`
  (`PrintMark-ThemeBinder-TocLeader-Glyph`): a character outside the basic plane (a surrogate pair, U+1F600 in the
  scalar form and U+10400 in the map form with a spacing of 3) is one character and binds as written, so does a letter
  with its accent in it, and nothing is reported.
- `ThemeBinder_Bind_TocLeader_UnknownKey_IsWarningPm0013WithFileAndLine` (`PrintMark-ThemeBinder-TocLeader-UnknownKey`):
  a map with a key `gap` is one `PM0013` warning at its line and the glyph and the spacing next to it are bound.
- `ThemeBinder_Bind_InlineCode_FamilySizeScaleColorAndBackground` (`PrintMark-ThemeBinder-InlineCodeStyle`): the family
  of `code` is the family of inline code, `inline-code` wins over it whatever the order of the keys and sets a size, a
  color, and a background, a scale alone binds with no size, `background: none` removes the panel, an unrelated theme
  keeps the built-in style, and `inline-code` is not a custom style.
- `ThemeBinder_Bind_InlineCode_InvalidValues_ReportErrorsWithFileAndLine`: a size with a scale is one error at the scale
  that keeps the built-in scale and no size, a size of 0.5, a scale of 5, and a color that is not one are each one
  `PM0012` error at their line, and an unknown key is one `PM0013`.
- `ThemeBinder_Bind_ListLineHeight_RangeAndInvalid` (`PrintMark-ThemeBinder-ListLineHeight`): 1.15 binds, the key stays
  unset when it is not written, and 0.4, 5.5, text, and a list are each one `PM0012` error at the line of the value
  with the line height unset.
- `ThemeBinder_Bind_RuleContentGap_HeaderFooterOnlyAndRange` (`PrintMark-ThemeBinder-RuleContentGap`, `-Invalid`,
  `-Placement`): 0 and `0.25in` bind on the rules of a header and a footer, a rule without the key has none, `-1pt`,
  `201pt`, `5%`, `1em`, and text are each one `PM0012` error at the line of the value, and the key on a cell rule and on
  a rule layer is an unknown key.
- `ThemeBinder_Bind_RuleContentGap_LayeredThemes_AbsentZeroAndInvalid` (`PrintMark-ThemeBinder-RuleContentGap`,
  `-Invalid`): over a lower layer with a gap of 8 points, a layer that writes no gap keeps the 8 points, a layer that
  writes 0 has a gap of zero, and a layer that writes `4em` is one `PM0012` error at the file and line of that layer and
  leaves the gap unset (the layout default of 3 points applies, the 8 points of the lower layer are not kept), while a
  footer rule with no gap in any layer has none.
- `ThemeBinder_Bind_RuleContentGap_InheritedTemplate_AbsentZeroAndInvalid` (`PrintMark-ThemeBinder-RuleContentGap`,
  `-Invalid`): a template that inherits a header rule with a gap of 8 and writes none has 8, one that writes 0 has zero,
  and one that writes `wide` is one `PM0012` error at its own line and has no gap, while the parent keeps its 8.
- `ThemeBinder_Bind_Spans_ReadKeysSizeAndSpacing` (`PrintMark-ThemeBinder-SpanStyles`,
  `PrintMark-ThemeBinder-SpanStyles-Background`): six classes bind with their keys: a bold label, a tinted italic class
  with a panel (written as a map), capitals with `0.08em` of spacing, `85%` of the size and a family, a class with `9pt`
  and `-0.5pt`, one with `1.2em`, `0.2mm` (converted to points), and a regular weight, and one that clears a panel
  (`background: none` is a clear and no color) and states no transform; the keys that a class does not state are unset,
  `spans` is not a custom style, and the built-in theme has none.
- `ThemeBinder_Bind_Spans_InvalidValues_ReportPm0012WithFileAndLine` (`PrintMark-ThemeBinder-SpanStyles-Invalid`,
  `PrintMark-ThemeBinder-SpanStyles-UnknownKey`): fifteen wrong values (sizes of 0.5, `20x`, `2000%`, `0.05em`, and a
  list; spacings of `50%`, 60, text, `6em`, and a list; a weight of `maybe`, a slant of 1, a color that is not one, a
  background that is a list, and `small-caps`) are each one `PM0012` error on the line of the value with the other
  values of the class kept and the wrong one unset; a class name that starts with a digit or holds a space and a class
  that is a number are `PM0012` errors that leave no class; a family that does not exist is a font problem (`PM0018`);
  and an unknown key is one `PM0013`.
- `ThemeBinder_Bind_Spans_UnknownFont_IsPm0018WithFileAndLine` (`PrintMark-ThemeBinder-SpanStyles-Font`): a class with a
  family that is neither bundled nor defined gives one `PM0018` error at the line of the family (not `PM0012`) and a
  size of 0.5 on the next line gives one `PM0012` error; the class keeps no family and keeps its bold.
- `ThemeBinder_Bind_Spans_BackgroundNone_IsAClearThatALaterColorResetsAndAnAbsentKeyKeeps`
  (`PrintMark-ThemeBinder-SpanStyles-Background`): a class with `none` is a clear and has no color, a class with a color
  is a panel and no clear, and a class that says nothing has neither; a template that restates the classes keeps a clear
  it does not mention (and its other key), clears a panel with `none`, and ends a clear with a color; in two theme
  layers a color over a `none` is a panel, a `none` over a color is a clear, and a layer that states another key keeps
  the clear.
- `ThemeBinder_Bind_Spans_InTemplateStyles_MergeWithTheRootClasses` (`PrintMark-ThemeBinder-SpanStyles-Templates`): a
  template that changes the color of one class, adds a class, and removes a class with `none` has its own set of classes
  with the changed class keeping its other values, while the theme and a template without styles keep the root classes.
- `ThemeBinder_Bind_SpanClasses_InCellsLayersAndSignatoryText_UnknownIsError` (`PrintMark-ThemeBinder-SpanClassCheck`,
  `-Layers`, `-Signatories`, `-PerText`): an undefined class in a signatory group heading, a header cell (in a list of
  lines), two text layer entries (a plain one and one written as a map) are four `PM0012` errors, each at the line of
  its text and naming the classes of `styles.spans`; a class that
  the theme defines, the title and empty text that use one, a header cell and a layer of a template that use its own
  class, and text with a bracket and no marker report nothing.
- `ThemeBinder_Bind_SpanClasses_InTemplateSlots_ReadTheClassesOfTheirTemplate`
  (`PrintMark-ThemeBinder-SpanClassCheck`): a template that defines the class `only_wide` and the style `note` under its
  own `styles` may use the class in a header and a footer cell and the style for its header with no report, while the
  class in a cell of the default template (which does not have it) and a class that nobody defines are two `PM0012`
  errors at the lines of their texts.
- `ThemeBinder_Bind_SpanClasses_InFooterCells_UnknownIsErrorAndDefinedIsAccepted`
  (`PrintMark-ThemeBinder-SpanClassCheck`): a footer with a defined class in a left cell, an undefined class in the
  center cell, and a list in the right cell that holds a defined class, an undefined class, and a text with a bracket
  and no marker, gives two `PM0012` errors of severity error, with the source of the theme file, at the lines of the
  center cell and of the undefined list entry, each naming its class, and nothing for the defined class and the plain
  text.
- `ThemeBinder_Bind_SpanClasses_SignatoryTitleAndEmptyText_UndefinedIsAnError`
  (`PrintMark-ThemeBinder-SpanClassCheck-Signatories`): an undefined class in the title, in the empty text of one group,
  and in a row template are three `PM0012` errors at their own lines, and a defined class in a heading and text without
  a span in the other group report nothing.
- `ThemeBinder_Bind_SpanClasses_SameUndefinedClassInTwoTexts_IsOneErrorForEachText`
  (`PrintMark-ThemeBinder-SpanClassCheck-PerText`): two cells on one line that name the same undefined class, and one
  cell that names it twice, are three errors at that line (one for each text), and a template that inherits the header
  adds none; `ThemeBinder_Bind_ProblemInInheritedTemplate_IsReportedOnce` links the same rule for a margin that every
  inheriting template binds again.
- `ThemeBinder_Bind_SignatoryLayout_TableOrStacked_DefaultLayersAndInvalid` (`PrintMark-ThemeBinder-SignatoryLayout`):
  the table layout by default, `stacked` and `table` bound, a higher layer winning, and `columns`, `stack`, `5`, and a
  list each one `PM0012` error at its file and line (also over a lower layer that says `stacked`) with the table layout
  in effect.
- `ThemeBinder_Bind_SignatoryRows_TemplatesAndTokens_DefaultLayersAndInvalid` (`PrintMark-ThemeBinder-SignatoryRows`):
  the four built-in rows by default; a row, rows with tokens of `44ch`, `2cm`, `1ch`, `200ch`, `1pt`, `2000pt`, `30mm`,
  `1in`, and `90`, and eight rows are bound; a higher layer wins; an empty list, nine rows, an empty text, a row of
  `none`, a scalar instead of a list, and tokens of `0ch`, `201ch`, `1.5ch`, `0pt`, `2001pt`, `50%`, `2em`, and `wide`
  are each one `PM0012` error at its file and line with the built-in rows in effect.
- `ThemeBinder_Bind_SignatoryRowStyle_StyleName_DefaultLayersAndInvalid` (`PrintMark-ThemeBinder-SignatoryRowStyle`):
  `body` by default, `h3`, `furn`, and a name that no style defines are bound (the binder does not look the name up),
  and a list and a map are each one `PM0012` error at their file and line with `body` in effect.
- `ThemeBinder_Bind_SignerGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid` (`PrintMark-ThemeBinder-SignerGap`): 14
  points by default; `10`, `0.5in`, `0`, `200`, `1cm`, and `5mm` bind in points; a higher layer wins; `-1`, `201`,
  `12em`, `5%`, text, and a list are each one `PM0012` error at their file and line with 14 points in effect.
- `ThemeBinder_Bind_SignatoryRowGap_AbsoluteLengthWithRange_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryRowGap` and `-Invalid`): no gap by default; `6`, `0.5in`, `0`, `200`, `1cm`, `5mm`,
  and `12pt` bind in points; a higher layer wins; `-1`, `200.5`, `12em`, `5%`, text, and a list are each one `PM0012`
  error at their file and line with no gap in effect.
- `ThemeBinder_Bind_SmallCaps_ReadsFontVariantAndSizeOnEveryAcceptingStyle` (`PrintMark-ThemeBinder-SmallCaps` and
  `-SmallCaps-Inheritance`): the
  variant and the size (in percent and in ems, with the ends 50% and 100%) bind on the body, headings, the contents
  title and levels, a custom style, the furniture, the table, and the caption; a heading that writes only a size has the
  variant off, a style that writes only the variant has the size 0.8, `normal` switches the variant off, and the
  contents levels that write none follow the body.
- `ThemeBinder_Bind_SmallCaps_InvalidValues_ReportPm0012WithFileAndLine` (`PrintMark-ThemeBinder-SmallCaps-Invalid`): a
  variant of `capitals`, `3`, and a list, and a size of 49%, 101%, 0.49em, 1.01em, `8pt`, `0.8`, text, and a list are
  each one `PM0012` error on a heading and on the table at their lines (two errors, no other diagnostic), the heading
  keeps the built-in look and the table keeps the small capitals of the body.
- `ThemeBinder_Bind_SmallCaps_OnBodyOnly_TableAndCaptionFollowTheBody` (`PrintMark-ThemeBinder-SmallCaps-Inheritance`):
  a body with small capitals of 75% gives the table and the caption the same, a table or caption that states another key
  keeps them, a table that says `normal` has none while the caption follows the body, and the built-in table and caption
  have none.
- `ThemeBinder_Bind_SmallCaps_OnCodeQuoteListRuleLinkAndInlineCode_IsUnknownKey`
  (`PrintMark-ThemeBinder-SmallCaps-Placement`): both keys on the six styles are one unknown key each at the line of the
  style (twelve `PM0013` warnings), the code style keeps the built-in values, and the body that writes a size has it.
- `ThemeBinder_Bind_SmallCaps_OnPageTemplateStyles_AreReadForTheTemplateOnly`
  (`PrintMark-ThemeBinder-SmallCaps-PageTemplates` and `-Invalid`): a template whose body says `normal` over a theme
  body of 75% small capitals has the variant off and the size 0.75, its first heading has the variant on at 0.6, a
  custom style has the variant on at 0.8, and a character style has the variant on at 0.7, while the theme body keeps
  small capitals, the theme has no character style, and the default template has no scoped theme; a second template with
  only a size for the second heading has that size and the variant off; a variant of `bold-caps`, a size of `8pt`, and
  the variant on the style `code` of a template are two `PM0012` errors and one `PM0013` warning at their lines.
- `ThemeBinder_Bind_SmallCaps_OnSpans_ReadsSwitchAndSize` (`PrintMark-ThemeBinder-SmallCaps-Spans`): a class with the
  variant and 75% binds both, `normal` binds false, a class with only a size binds only the size, and a class without
  the keys has both unset; a variant of `capitals` and sizes of `12pt`, 40%, and 1.5em are each one `PM0012` error at
  their line that leaves the class with its other values.
- `ThemeBinder_Bind_KeepSpaceAtTop_ReadsSwitchOnBlockStyles` (`PrintMark-ThemeBinder-KeepSpaceAtTop`): the setting binds
  on the body, the first heading (with its space before), a contents level, and a custom style, `false` on a heading
  binds, the contents title follows the first heading unless it states its own, a style that writes nothing has it off,
  and the built-in styles have it off.
- `ThemeBinder_Bind_KeepSpaceAtTop_OnPageTemplateStyles_AreReadForTheTemplateOnly`
  (`PrintMark-ThemeBinder-KeepSpaceAtTop-PageTemplates`): a template whose body keeps its space and whose first heading
  says false (over a theme that keeps the space of the first heading) has the body on and the heading off, and a custom
  style on, while the theme body stays off and the theme heading on; a second template that writes the second heading
  has the first heading of the theme (on) and the second on, with the body off; the default template has no scoped
  theme; a value of `perhaps` in a template is one `PM0012` error and the key on its caption one `PM0013` warning, at
  their lines.
- `ThemeBinder_Bind_KeepSpaceAtTop_InvalidAndUnsupportedPlaces_Report` (`PrintMark-ThemeBinder-KeepSpaceAtTop-Invalid`
  and `-Placement`): a value of `maybe` and `1` are two `PM0012` errors at their lines that keep the setting off, the
  key on the caption, code, quote, list, rule, and link styles is one `PM0013` warning each at its line and is not
  applied, and there is no other diagnostic.
- `ThemeBinder_Bind_FidelityKeys_RestatedDefaults_EqualTheThemeWithoutThem`
  (`PrintMark-ThemeBinder-TocConnectorLine-Defaults`, `-TocLeader-Defaults`, `-SignatoryRowGap-Defaults`,
  `-SmallCaps-Defaults`, and `-KeepSpaceAtTop-Defaults`): a theme that writes the dot as a leader map, no connector, a
  row gap of zero, the variant `normal`, the size 80% (and 0.8em), and no kept space on the body, a heading, the
  contents title and a level, the table, the caption, and the furniture binds with no diagnostic to a navigation,
  signatories, body, headings, table, caption, and contents styles that are equal to those of a theme that writes none
  of the keys.
- `ThemeBinder_Bind_SignatoryLineStyle_RuleOrUnderscore_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryLineStyle`): `rule` by default, `underscore` and `rule` bound, `dashed`, `5`, and a
  list each one `PM0012` error with `rule` in effect.
- `ThemeBinder_Bind_SignatoryLineLength_AbsoluteLengthWithRange_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryLineLength`): 160 points by default; `120`, `5cm`, `1pt`, `2000pt`, `2in`, and `30mm`
  bind in points; `0`, `0.5pt`, `2001pt`, `50%`, `2em`, text, and a list are each one `PM0012` error with 160 points in
  effect.
- `ThemeBinder_Bind_SignatoryLineDrop_AbsoluteLengthWithRange_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryLineDrop`): 1.5 points by default; `2mm`, `0`, `20`, and `0.1in` bind in points;
  `-1`, `21`, `50%`, `1em`, text, and a list are each one `PM0012` error with 1.5 points in effect.
- `ThemeBinder_Bind_SignatoryEmptyTextAlign_LeftCenterRight_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryEmptyTextAlign`): no alignment by default, `center`, `right`, and `left` bound,
  `middle`, `justify`, `5`, and a list each one `PM0012` error with no alignment in effect.
- `ThemeBinder_Bind_SignatoryEmptyTextInset_OneLengthOrBothSides_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryEmptyTextInset`): zero on both sides by default; one length (`8`, `400`, `0.5in`) is
  both sides, a map gives its sides (`{left: 4, right: 2}`, `{left: 4}` with a right side of zero, `{right: 6}`, and
  units); `-4`, `401`, `5%`, `2em`, text, a left side of `5%`, a right side of 401, and a list are each one `PM0012`
  error with zero on both sides in effect.
- `ThemeBinder_Bind_SignatoryEmptyTextColumns_FirstAndLastColumn_DefaultLayersAndInvalid`
  (`PrintMark-ThemeBinder-SignatoryEmptyTextColumns`): no columns by default, `[name, role]` and `[role, company]`
  bound, one name, three names, an empty list, and a list with an empty name each one `PM0012` error with no columns in
  effect.
- `ThemeBinder_Bind_SignatoryLineAndEmptyText_UnknownKey_IsWarningPm0013WithFileAndLine`
  (`PrintMark-ThemeBinder-SignatoryLineAndEmptyText`): a `weight` under `line` and a `gap` under `empty-text` are two
  `PM0013` warnings with the file and line, no error, and the length and the alignment next to them are bound.
- `ThemeBinder_Bind_StackedSignatories_ReadsLayoutRowsLineAndEmptyText` (`PrintMark-ThemeBinder-SignatoryRows`): a theme
  with the stacked layout, two row templates (one with a defined span class and a line token in centimeters), a row
  style, a signer gap of half an inch, an underscore line of 5 centimeters with a drop of 2 millimeters, and an empty
  text aligned right with one inset and two columns binds without a diagnostic with those values in points, and a theme
  that restates the defaults binds to the default style.
- `ThemeBinder_Bind_StackedSignatories_InvalidValues_ReportPm0012WithFileAndLine`: the wrong values of all options in
  one theme (a layout of `columns`, an empty list of rows, a row style that is a list, a signer gap in `em`, a line with
  an unknown style, a length in percent, a drop of 30, an alignment of `middle`, a negative inset, and one column) are
  ten `PM0012` errors at their own lines with the unknown keys `weight` and `gap` as warnings and the default style in
  effect; rows that are empty or have a token of 0 characters or of `wide` are errors at their own lines, and nine rows
  are an error.
- `ThemeBinder_Bind_StackedSignatories_RowSpanClassNotDefined_IsAnError`
  (`PrintMark-ThemeBinder-SpanClassCheck-Signatories`): a row with a class that `styles.spans` does not define, written
  before the styles in the file, is one `PM0012` error at the line of the row, and the row with a defined class is not
  reported.
- `ThemeBinder_Bind_SignatoriesLayer_LayoutAndRows_AreReadAndInvalidOnesReported`
  (`PrintMark-ThemeBinder-SignatoriesLayerLayout`): a signatories layer reads its layout and its rows (checked against
  the classes of its template) and a layer without them has none; a layout of `rows`, a line token of 0 characters, an
  undefined class, and an empty row in a layer are errors at their lines.
