### Theme Verification

This document describes the unit-level verification strategy for the `Theme` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/ThemeTests.cs`. The tests build a small `Theme` by hand (with distinct
values for each heading level, so that reads can be told apart) and do not use `BuiltInTheme`, so that they depend only
on the unit under test and on its documented dependency: the token kinds of `CodeHighlighter` and the page side of
`PageTemplate`, used as values. Nothing is mocked. The defaults of the sections that a theme file can add (tables,
figures, navigation, signatories, revisions, admonitions, and code tokens) are verified by reading them from a theme
that sets nothing; the way that a theme file sets them is verified with the `ThemeBinder` unit.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A wrong content area, a style that does not carry its supplied
values, a heading style of the wrong level, a level or a heading count other than six that is accepted, a color text
that is not exactly #RRGGBB and is accepted, a length that is converted wrongly or that is accepted from text that is
not a length, a theme that changes when a list that was supplied for it is changed, a variant that changes its original,
two themes that are equal although one section (or one constant) differs, a connector, row gap, small capitals, or
kept-space setting that is not part of equality, a default that is missing or wrong, an
admonition name that has no style, or a color of the default token palette that is not readable on the code panel is a
failure.

#### Test Scenarios

- `Theme_PageSetup_ContentArea_IsPageMinusMargins`: a 600 by 800 page with margins of 50, 40, 60, and 30 has a content
  area of 530 by 690.
- `Theme_Styles_EveryStyleFamily_ReturnsTheValuesSupplied`: body text, code, inline code, link, quotation, list, rule,
  and furniture styles return the values they were created with.
- `Theme_Styles_LinksAndQuotations_ReturnTheValuesSupplied`, `Theme_Styles_ListsAndRules_ReturnTheValuesSupplied`,
  `Theme_Styles_RunningHeaderAndFooter_ReturnTheValuesSupplied`: each of these families returns the values it was
  created with.
- `Theme_GetHeading_ValidLevel_ReturnsStyleOfThatLevel`: levels one to six return the style supplied for each level.
- `Theme_GetHeading_LevelOutOfRange_ThrowsArgumentOutOfRangeException`: levels 0, 7, and the extremes of the integer
  range are rejected; levels 1 and 6 are accepted.
- `Theme_Headings_NotExactlySix_AreRejected`: a heading list of none, five, or seven styles, or null, is rejected on
  creation and in a `with` variant, and level 7 stays rejected.
- `Theme_Headings_SuppliedListChangedAfterwards_ThemeIsUnchanged`: replacing and removing entries of the supplied list
  does not change the theme.
- `Theme_Headings_ReadBack_CannotBeModifiedAndVariantsDoNotShare`: the list read back throws on modification, and a
  variant with other headings neither changes the original nor follows later changes of its supplied list.
- `Theme_ListStyle_Bullets_AreCopiedReadOnlyAndNeverEmpty`: the bullets are copied, read-only, and never empty or null.
- `Theme_Dictionaries_SourceChangedAfterwards_ThemeIsUnchanged`: the dictionaries of fonts, styles, templates, and
  admonitions are copies: changing the source afterwards does not change the theme, the exposed dictionaries throw when
  changed through their dictionary interface, the original theme is untouched, and a null dictionary is rejected.
- `Theme_AdmonitionDefaults_Shared_CannotBeChanged`: the shared default admonition styles and aliases are frozen, and a
  dictionary given with its own key comparison keeps it.
- `Theme_SignatoryAndRevisionLists_SourceChangedAfterwards_StyleIsUnchanged`: the group, column, and revision column
  lists are copies, the exposed lists and the shared default lists cannot be changed, and a null list is rejected.
- `Theme_Equality_SameValuesInSeparateLists_IsEqual`: themes and list styles from separate equal lists are equal with
  equal hash codes, and a different entry in either list makes them unequal.
- `Theme_Equality_AnyStyleSectionDiffers_IsNotEqual`: a variant that differs in typography, heading numbers, defaults,
  table, caption, figure, navigation, custom styles, fonts, or admonitions is unequal to the theme and to the other
  variants, and two themes with equal custom styles in separate collections are equal with equal hash codes.
- `Theme_GetHashCode_NamedCollections_EqualContentHashesAlikeAndDifferentContentIsNotEqual`
  (`PrintMark-Theme-ValueEquality`, `PrintMark-Theme-ValueEquality-Hash`): for each named collection (character styles
  with a changed value, with another key, and with a clear of the background; styles; constants; fonts; admonitions;
  templates) two themes made from equal content in separate instances are equal and have the same hash code, and a theme
  whose collection has the same number of entries but another value is not equal; unequal themes are not required to
  have different hash codes.
- `Theme_WithExpression_ProducesVariantAndLeavesOriginalUnchanged`: a variant with justified body and numbered headings
  carries the changes and the original keeps its values.
- `Theme_Rgb_FromHex_ValidText_ReturnsComponents`: black, white, and a lower-case color parse to their components.
- `Theme_Rgb_FromHex_InvalidText_ThrowsFormatException`: text that is not a number sign and six hexadecimal digits is
  rejected.
- `Theme_Rgb_FromHex_Null_ThrowsArgumentNullException`: null is rejected.
- `Theme_Rgb_ContrastRatio_ExtremesAndSymmetry`: black on white is 21, a color against itself is 1, the order of the
  arguments does not matter, and a mid gray on white is close to 4.5.
- `Theme_Length_Parse_ConvertsUnitsToPoints`: 12, 12pt, 1in, 25.4mm, 2.54cm, and 50% (of 200 points) convert to 12, 12,
  72, 72, 72, and 100 points.
- `Theme_Length_TryParse_InvalidText_ReturnsFalse`: empty text, words, a unit without a number, a number with an unknown
  unit, and values that are not finite are not lengths.
- `Theme_Length_TryParse_NullText_ReturnsFalseWithZero`: a missing text is not a length: false and zero points, no
  exception.
- `Theme_Length_ToPoints_PercentAndEm_UseTheirReferences`: a length keeps the unit it was written in, a percentage is
  taken of the reference given, and an em is taken of the font size (11 points when none is given).
- `Theme_BlockStyle_PagePlacement_DefaultsToNoneAndCarriesWhatIsGiven`: a block style starts no page and keeps no block
  by default, and a variant carries a right-hand page start and a keep-with-next.
- `Theme_FindText_BuiltInAndCustomNames_ReturnTheTextStyle`: the names furn, body, code, and h1 to h6 give the text
  style of their part, a custom style wins even under a built-in name, and unknown names (including h0, h7, and h) give
  none.
- `Theme_TocStyles_NotNamed_FollowHeadingAndBodyStyles`: the contents title follows the first heading style with room
  below and no page start, level 1 entries are bold with room above, deeper entries follow the body, levels outside 1 to
  6 use the nearest level, and a named style is used instead.
- `Theme_EffectiveTable_NoTableStyle_FollowsBodyText`: a theme without a table style has the default that follows the
  body family and color (header, stripes, lines, caption position, numbering, and label), and a style that is set is
  the one in effect, for the caption too.
- `Theme_TableStyle_For_NullBodyText_ThrowsArgumentNullException`: the default table and caption styles need a body
  text style.
- `Theme_Figure_Default_CentersNumberedFiguresWithCaptionBelow`: centered, 80 percent of the content height, numbered
  caption below, spacing, and 300 dpi.
- `Theme_Navigation_Default_HasOutlineAndDottedContents`: bookmarks for six levels with the first open, and a dotted
  table of contents three levels deep.
- `Theme_Signatories_Default_HasGroupsColumnsAndInvisibleAnchors`: authors, reviewers (not shown when empty), and
  approvers; five columns of which two are lines; headers; white anchors; no signature fields.
- `Theme_Revisions_Default_HasFourColumnsOldestFirst`: the title, the key, four columns, the text for none, and the
  order.
- `Theme_SignatoryStyle_Equals_ComparesListsByContent`: a copy of the columns is equal with an equal hash code, one
  column fewer is unequal, and a theme with another signatory or revision style is unequal.
- `Theme_FindAdmonition_NamesAndAliases_ReturnStyleAndTitle`: the five names have their own styles and titles with
  different bars, aliases give the style and title of the name they stand for, and every title is readable on its fill.
- `Theme_FindAdmonition_UnknownName_UsesNoteStyleWithCapitalizedName`: a name without a style takes the note style of
  the theme with a title made from the name, and the styles that a theme adds or changes are used.
- `Theme_TokenColors_Default_IsReadableAndUsedWhenNoPaletteIsGiven`: code without a palette uses the default one, nine
  kinds of token have a color that reaches 4.5 to 1 on the code background of the built-in theme, and plain text and
  punctuation have none.
- `Theme_TokenColors_Default_IsReadableOnTheCodeStyleBackground`: the default palette reaches 4.5 to 1 on the
  background that a code style actually has, for the built-in panel and for two other light backgrounds, read from the
  code style and not assumed.
- `Theme_CodeStyle_TokenPaletteAndDefaults_AreReturned`: each kind of token returns the color given for it, the values
  given for highlight, line numbers, and caption are in effect, and the defaults apply otherwise.
- `Theme_Constants_AreASnapshotAndPartOfEquality`: a theme has no constants by default; constants that are supplied are
  copied (a later change of the supplied dictionary does not reach the theme, a null value is rejected, and the
  dictionary that is read cannot be modified); two themes with the same constants are equal with the same hash code, and
  one extra, missing, or different constant makes them unequal.
- `Theme_TextStyle_TransformDefaultsNone`: the text styles of the built-in theme (body, six headings, table, caption)
  have no transform, a toc level has no indent, and a style with a transform is not equal to one without.
- `Theme_TableAndCaptionStyleFor_PreserveTheTransformOfTheBody`: the default table and caption styles of a theme whose
  body is uppercase, and `TableStyle.For` and `CaptionStyle.For` of a lower-case body style, have that transform, with
  every other member as without it, and the plain theme has none.
- `Theme_TextTransforms_Apply_ChangesOnlyTheLetters`: `none` leaves "Orchard Lane 12" as it is, `uppercase` gives
  "ORCHARD LANE 12", `lowercase` gives "orchard lane 12", and an empty text stays empty.
- `Theme_TocStyle_ConnectorDefaultsNull`: the contents style prints page numbers and has no connector by default, two
  connectors with the same glyph, color, and levels (also when the levels are in different kinds of list) are equal with
  the same hash code, one with other levels is not, and two contents styles with such connectors are equal.
- `Theme_TocConnector_Levels_AreAnImmutableSnapshot`: a list that is changed after the connector was made does not
  change the levels, the hash code, or the equality; the levels and the default levels cannot be changed through a cast
  to a list (the attempt throws), and the default levels stay 2 to 6.
- `Theme_TableStyle_NewOptions_DefaultToCurrentBehavior`: a default table style has no frame color (the frame has the
  color of the lines), text at the top, stripes from the second row, no padding of its own sides and no share of the
  width, and its four sides read the vertical and horizontal padding (3 and 5 points); a style with a padding of four
  sides and a frame color answers with those values and keeps the color of the lines.
- `Theme_TextStyle_LetterSpacing_DefaultsToZeroAndTablesFollowTheBody` (`PrintMark-Theme-LetterSpacing`): a text style
  has no letter spacing unless given, a style with one is not equal to one without, and the default table and caption
  styles and the default contents style follow the spacing of the body style with every other member unchanged.
- `Theme_TocStyle_NumberGap_DefaultsNullAndTakesPartInEquality` (`PrintMark-Theme-TocNumberGap`): the contents style has
  no number gap by default, a gap gives a distance for each level (the last for the deeper levels), and two styles with
  the same gaps are equal while one with another gap is not.
- `Theme_TocConnector_LineStyle_DefaultsAndTakesPartInEqualityAndHash` (`PrintMark-Theme-TocConnectorLine`): a connector
  is a glyph of 0.5 points with no length by default, a drawn connector has an empty glyph, equal connectors in separate
  instances hash alike, a style, a width, a length, a missing length (also against a length of 0), and other levels each
  make connectors unequal, and a width or length that differs by 1e-7 is equal with the same hash code while 2e-6 is
  not. A missing length is equal to a missing length only; a stated length is compared by its value to the millionth of
  a point.
- `Theme_TocStyle_LeaderSpacing_DefaultsNullAndTakesPartInEquality` (`PrintMark-Theme-TocLeaderSpacing`): the contents
  style has no leader spacing by default (and the dot as leader), a spacing of zero is a spacing and differs from none,
  and two styles with the same spacing are equal with the same hash code.
- `Theme_SignatoryStyle_RowGap_DefaultsToZeroAndTakesPartInEqualityAndHash` (`PrintMark-Theme-SignatoryRowGap`): a
  signatory style has no gap between row templates by default, a style with a gap is not equal to one without, two
  styles with the same gap are equal with the same hash code, and a gap that differs by 1e-7 is equal (2e-6 is not).
- `Theme_SignatoryStyle_EmptyRows_DefaultToNullAreCopiedAndTakePartInEqualityAndHash`
  (`PrintMark-Theme-SignatoryEmptyRows`): a signatory style has no empty rows by default, copies the rows it is given
  (a later change of the source is not seen), cannot be changed through its list interface, rejects a null row, keeps
  an absent list absent through a `with` expression, and a style with rows is unequal to one without and to one with
  other rows, and equal with the same hash code to one with the same rows.
- `Theme_TextStyle_SmallCaps_DefaultsOffAt80PercentAndTablesFollowTheBody` (`PrintMark-Theme-SmallCaps`): a text style
  has no small capitals and the size 0.8 unless given, both members make styles unequal, the default table, caption, and
  contents styles follow the variant and the size of the body style with every other member unchanged, and a character
  style leaves both unset and counts them in its equality.
- `Theme_TextStyle_SmallCaps_PageTemplateScopedTheme_TakesPartInEquality` (`PrintMark-Theme-SmallCaps`): two themes
  whose page template has a scoped theme that differs only in the variant, or in the size, of the first heading style
  are not equal, and two with the same scoped small capitals are equal with the same hash code.
- `Theme_BlockStyle_KeepSpaceAtTop_PageTemplateScopedTheme_TakesPartInEquality` (`PrintMark-Theme-KeepSpaceAtTop`): two
  themes whose page template has a scoped theme that differs only in the kept space of the body style are not equal, and
  two with the same setting are equal with the same hash code.
- `Theme_BlockStyle_KeepSpaceAtTop_DefaultsFalseAndTocTitleFollowsTheFirstHeading` (`PrintMark-Theme-KeepSpaceAtTop`):
  no block style keeps its space at the top by default, the setting makes styles and themes unequal, and the contents
  title (also through `DefaultTocStyle`) follows the setting of the first heading style while the contents entries do
  not.
- `Theme_InlineCodeStyle_SizeAndColor_DefaultToNull` (`PrintMark-Theme-InlineCodeSize`): the inline code style has no
  size and no color by default and a scale of 0.9, a style with a size and a color answers with them and is not equal to
  one without, and a style built with the three original members equals the default.
- `Theme_ListStyle_LineHeight_DefaultsToNullAndTakesPartInEquality` (`PrintMark-Theme-ListLineHeight`): a list style has
  no line height by default, two styles with equal bullets and values are equal with the same hash code, and a line
  height makes them unequal.
- `FontWeight_*` (`PrintMark-Theme-TextWeight`, in `FontWeightTests.cs`): `_TryParse_Keyword_ReturnsItsWeight` (the ten
  keywords, with `normal` as `regular`, quoted or not), `_TryParse_NumberInRange_ReturnsIt` (100, 350, 450, and 900),
  `_TryParse_NotAWeight_ReturnsFalse` (99, 901, 950, a fraction, a sign, an exponent, a quoted number, a keyword in
  another case, `bolder`, and an empty text are refused with weight 0), `_TryParse_NullText_Throws`,
  `_NameOf_Weight_ReturnsTheNameOrTheNumber` (Thin to Black, and the number for 350 and 1000),
  `_Names_OneKeywordForEachOfTheNineWeightsInOrder`, `_Strong_RaisesToBoldAndNeverLowers` (100 to 699 give 700, and 700,
  800, and 900 stay), `_Class_IsBoldFrom600AndRegularBelow`, `_Of_Flag_Is700Or400`, and
  `_FaceSlots_NameTheFileKeyOfEachWeightAndSlant` (the 18 distinct keys, the four basic ones first, with the weight and
  slant of each).
- `Theme_Spans_DefaultEmptyAndSnapshotAndEquality` (`PrintMark-Theme-SpanStyles`): a theme has no character styles by
  default, copies the dictionary it is given (a class added afterwards is not in the theme), is equal (with the same
  hash code) to a theme with the same classes and not equal to one with another class value, rejects a null dictionary,
  and a character style that states nothing has every value unset.
- `Theme_SpanStyle_BackgroundStates_ReplaceClearOrKeepTheEnclosingPanel` (`PrintMark-Theme-SpanStyles-Background`): a
  class with a color, one with a clear, and one that states nothing are three different styles, and applied to text with
  a panel they replace the panel, clear it, and keep it.
- `Theme_SizeSpec_Resolve_AbsoluteIgnoresTheReferenceAndRelativeScalesIt` (`PrintMark-Theme-SpanStyles`): an absolute
  length of 9 points is 9 whatever the reference, and a multiple of 0.85 and of -0.08 are those multiples of 20 and 10.
- `Theme_SignatoryStyle_StackedMembers_DefaultAndTakePartInEquality` (`PrintMark-Theme-SignatoryLayoutStyle`): a
  signatory style is a table with the four built-in rows, the body row style, 14 points between signers, no placement of
  the empty text, and a rule line of 160 points with a drop of 1.5 by default; the rows are copied (a row added later is
  not in the style), a style with the same values is equal with the same hash code, each of the layout, the rows, the
  row style, the signer gap, the empty text, and the line style, length, and drop makes two styles unequal, a null list
  of rows is rejected, and the columns of an empty text are copied and compared by content.
- `Theme_SignatoryStyle_EveryMember_TakesPartInEqualityAndHash` (`PrintMark-Theme-SignatoryEquality`,
  `PrintMark-Theme-SignatoryHash`): for each of the sixteen members (title, groups, columns, column headers, row height,
  group heading style, empty style, line, repeat of headings, anchors, signature fields, layout, rows, row style, signer
  gap, and empty text with its alignment and columns), a style that changes only that member (also a list of the same
  length with other content) is not equal to the default, and two styles built the same way in separate instances are
  equal with the same hash code.
- `Theme_SignatoryStyle_LengthsToTheMillionthOfAPoint_AreEqualAndHashAlike` (`PrintMark-Theme-SignatoryEquality`,
  `PrintMark-Theme-SignatoryHash`): the row height, the signer gap, and the two insets of the empty text that differ by
  a tenth of a millionth of a point are equal with the same hash code, and ones that differ by two millionths are not
  equal.
- `Theme_SignatoryLineToken_TryParse_ReadsNameAndLength`, `Theme_SignatoryLineToken_TryParse_OtherNames_AreNotLines`,
  and `Theme_SignatoryLineToken_TryParse_WrongLength_IsAProblem` (`PrintMark-Theme-SignatoryLineToken`): both line names
  are read with no length, with a length in characters (also with spaces around the number), and with a length in
  points, centimeters, and inches converted to points; `name`, `signature`, and `name:44ch` are not line tokens; and
  lengths of 0 or 201 characters, 1.5 characters, 0 or 3000 points, a percentage, an `em`, a word, and nothing are
  problems that quote the length and give no token; a null expression is rejected.
- `Theme_SignatoryStyle_Continuation_DefaultsToTheMarkerAndNoTemplate` (`PrintMark-Theme-SignatoryContinuation`): the
  default style has the marker `(continued)` and no continuation template, and a style can have an empty marker and a
  template; `Theme_SignatoryStyle_EveryMember_TakesPartInEqualityAndHash` also covers both members.
- `Theme_SignatoryStyle_GroupHeadings_DefaultToShownAndTheChoiceOfAGroupWins`
  (`PrintMark-Theme-SignatoryGroupHeadings`): the default style prints the group headings and a group without a choice
  (the five-argument form) has none and follows the theme; with the headings off a group that chooses `true` prints its
  heading, and with them on a group that chooses `false` does not; a null group is rejected; the two switches make two
  styles unequal with different hash codes. `Theme_SignatoryStyle_EveryMember_TakesPartInEqualityAndHash` also covers
  the theme switch and the choice of a group.
- `Theme_SignatoryRowWidth_TryParse_ReadsEveryUnit` (`PrintMark-Theme-SignatoryRowWidth`, a theory): `60pt`, `60`,
  `12.5 pt`, `25.4mm`, `2.54cm`, `1in`, `0.1pt`, `2000pt` are widths in points (72 for the last three of the
  inches) and `12ch`, ` 1 ch`, and `200ch` are widths in characters, with no problem, and a character is the width
  that the caller gives.
- `Theme_SignatoryRowWidth_TryParse_Malformed_IsAProblem` (`PrintMark-Theme-SignatoryRowWidth`, a theory): `60xx`,
  `0pt`, `0`, `-5pt`, `abc`, nothing, white space, `pt`, `2em`, `10%`, `2000.1pt`, `0ch`, `201ch`, `1.5ch`, `-3ch`,
  `ch`, and null are not widths and have a problem that says what a width is.
- `Theme_SignatoryRowToken_IsGap_NeedsTheNameAndAColon` (`PrintMark-Theme-SignatoryRowWidth`, a theory): `gap:60pt`,
  `gap : 5mm`, `gap:`, and `gap:bad` are gaps with the text after the colon, `gap`, `gaps:60pt`, and `name:60pt` are
  not, a line token is not a field, `group:60pt` is, and a null expression is rejected.
- `Theme_SignatoryRowAlign_TryParse_ReadsLeftCenterRight` (`PrintMark-Theme-SignatoryRowAlign`, a theory): `left`,
  `center`, `right`, and `right` with white space around it are alignments, and no word (null) is left, with no
  problem.
- `Theme_SignatoryRowAlign_TryParse_Malformed_IsAProblem` (`PrintMark-Theme-SignatoryRowAlign`, a theory): nothing,
  white space, `Right`, `CENTER`, `justify`, `middle`, and `80pt` are not alignments, leave the alignment at left, and
  have a problem that names the three words.
- `ThemeBinder_TitleStyles_NoneSet_FallBackToH1AndTocTitle` (`PrintMark-Theme-PartTitleStyles`, a theory of no styles,
  `h1` only, and `h1` with `toc-title`; in `Theming/ThemeBinderTitleStyleTests.cs`): no title style is stored, the style
  of `revisions-title` and `signatories-title` is the first heading level, and that of `list-title`, the two per-list
  titles, and `toc-title` is the contents title.
- `ThemeBinder_TitleStyles_ListChain_PerListThenListTitleThenTocTitle` (`PrintMark-Theme-PartTitleStyles`): with only
  `toc-title` both list titles have its size, with `list-title` they have its size, and with `list-of-tables-title` that
  list has its own size while the figures keep the one of `list-title`.
- `ThemeBinder_TitleStyles_ThemeEquality_ComparesTheStyles` (`PrintMark-Theme-PartTitleStyles`): themes with the same
  styles are equal with the same hash code, and a theme with a title style differs from one without it.
- `ThemeBinder_TableAlign_Equality_ComparesTheKeys` (`PrintMark-Theme-TableAlignment`; in
  `Theming/ThemeBinderTableAlignTests.cs`): table styles with the same keys are equal with the same hash code, a key
  makes them differ, and a theme with the other table style is another theme.
- `ThemeBinder_TableAlign_GeneratedColumns_AreUnsetUnlessTheThemeGivesOne` (`PrintMark-Theme-TableAlignment`): a column
  of `revisions` and of `signatories` has no alignment unless the theme gives one, in the built-in theme and in a custom
  one.

The scenarios of the Markdown styles are in `Theming/MarkdownStyleTests.cs`:

- `MarkdownStyle_Equality_DiffersInEveryNewValueAndHashesTheSame` (`PrintMark-Theme-MarkdownStyles`): two themes that
  differ in one of the definition style values, the three task values of the list style, or the three numbers of scripts
  are not equal, equal themes have the same hash code, and a theme without them has the documented defaults.

- `FootnoteStyle_Defaults_AreTheDocumentedValues`, `FootnoteStyle_BuiltInThemeFile_BindsToTheDefaults`, and
  `FootnoteStyle_Equality_DiffersInEveryValueAndHashesTheSame` (`PrintMark-Theme-FootnoteStyle`): the built-in theme and
  the built-in theme file have the documented footnote values (one run of numbers, a raised number in the link color,
  the notes at 85 percent of the body size, the label, a third-width rule of half a point, 2 points between notes, and
  0.4 of a page), and two themes that differ in one of the fourteen values are not equal, with equal themes hashing the
  same.

The numbering of appendices is in `Theming/AppendixNumberingTests.cs`:

- `AppendixNumbering_Letter_Style_WritesTheCount` and `HeadingNumbering_FormatNumber_WithFirst_ReplacesTheFirstCounter`
  (`PrintMark-Theme-AppendixNumbering`): the letters are A, Z, AA, AZ, BA, AAA, small letters, and numbers, a count of 0
  is the first letter, and the letter takes the place of the first counter of the format ("B.3.4", "B"), also below a
  depth that is not numbered (no number) and for a format that does not name the depth ("B.3").

The style of cross-references is in `Theming/CrossReferenceStyleTests.cs`:

- `CrossReferenceStyle_Defaults_AreTheDocumentedValues`, `CrossReferenceStyle_PrefixOf_ChoosesByKind`, and
  `CrossReferenceStyle_Equality_DiffersInEveryValueAndHashesTheSame` (`PrintMark-Theme-CrossReferenceStyle`): the
  defaults are Figure/Figures to Appendix/Appendices, links, ranges, `, `, an en dash, `{reference} on page {page}`, and
  no color or underline, a theme without the section has them; each kind has its words and the appendix words only for
  an appendix; and styles that differ in any of the thirteen values are not equal.

The places of the templates are in `Theming/FieldTemplateLocationTests.cs`:

- `Theme_TemplateOrigins_RecordsFileAndLineOfEachFieldTemplate` (`PrintMark-Theme-TemplateOrigins`): a theme with a
  header cell and a footer cell that have the same text `Doc {docnumber}` records the file and line of the first of
  them, records no place for a text without a field, and is equal to the same theme without the places (and has the same
  hash code). `Theme_TemplateOrigins_TemplateWithOnlyAClosingBrace_IsRecorded`: a header cell that is only `}` and one
  with a closing brace in the middle are recorded at their file and line.
