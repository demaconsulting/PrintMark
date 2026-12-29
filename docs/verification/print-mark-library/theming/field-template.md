### FieldTemplate Verification

This document describes the unit-level verification strategy for the `FieldTemplate` unit.

#### Verification Approach

The unit is verified by unit tests in `Theming/FieldTemplateTests.cs`. The tests build a small metadata tree from YAML
text with the metadata reader and expand templates against it with real contexts. The late fields that the layout stage
supplies are provided by two small contexts derived from the base context inside the test class (one that supplies the
page and the number of pages, one that answers every late field with its own name), so the unit is verified without the
layout stage. Nothing is mocked.

#### Test Environment

No setup beyond the standard test runner.

#### Acceptance Criteria

All scenarios below pass on every target framework. A field that expands to a wrong value, a default that is used when
the field has a value or is not used when it is missing, a missing or malformed field that is not reported with the
documented severity and code, a page field that is not taken from the context or that a metadata key can replace, a
literal brace that is lost, a filter that changes the literal text, a theme constant that is read from the metadata or
that is expanded again, a metadata value that hides a constant without the warning, or a null argument that is accepted
is a failure.

#### Test Scenarios

##### Fields

- `FieldTemplate_Expand_FieldsAndPaths_ExpandFromMetadata`: text without fields is unchanged and `{title}`, `{version}`,
  and a nested path expand from the metadata.
- `FieldTemplate_Expand_StandardDocumentFields_ExpandFromMetadata`: the document number, version, title, date, and a
  custom key expand together.
- `FieldTemplate_Expand_WildcardAndList_JoinWithComma`: a wildcard path and a list expand to all values joined with a
  comma and a space.
- `FieldTemplate_Expand_Default_AppliesWhenMissingOrEmpty`: a default applies to a missing and to an empty value, not to
  a present one, and an empty default is silent.
- `FieldTemplate_Expand_DoubledBraces_AreLiteral`: doubled braces are single literal braces.
- `FieldTemplate_Expand_BrVariants_BecomeLineFeed`, `FieldTemplate_Expand_TemplateBr_Untouched`,
  `FieldTemplate_Expand_BlockScalarTrailingNewline_Dropped`,
  `FieldTemplate_Expand_OtherConsumers_MetadataKeepsTheTextAsWritten`, and
  `FieldTemplate_WithLineBreaks_CopiesTheTreeAndKeepsTheOriginal` (`PrintMark-FieldTemplate-LineBreaksCopy`): the tags
  `<br>`, `<br/>`, and `<br />` in any case and the line endings of a value become line feeds, the one line feed at the
  end of a block scalar is dropped, a tag in the template or in a theme constant stays as written, the metadata keeps
  the text as written, and the copy of a tree made for the signers has the same line feeds without changing the
  original.
- `FieldTemplate_Expand_Filter_AppliesToValuesOnly`: the filter changes the values and not the text around them.

##### Missing and malformed fields

- `FieldTemplate_Expand_MissingField_ReportsInfoOrWarningWhenStrict`: a missing field expands to nothing with an
  information diagnostic that has the source and line, a warning when strict, and nothing for a deliberately empty
  value.
- `FieldTemplate_Expand_UnknownPartField_ReportsMissingField`: a part field that the part does not have is reported
  like a missing field.
- `FieldTemplate_Expand_MissingFieldWithMetadataPlace_IsReportedAtTheMetadataAndNamesTheTemplate` (a theory of lenient
  and strict contexts; `PrintMark-FieldTemplate-MissingFieldLocation`): with a metadata place (`printmark.yaml`, line
  5) the missing field is reported at that file and line as information, or as a warning when strict (never an error),
  and the message names the theme file and line that the caller gave for the template.
- `FieldTemplate_Expand_KeySetNowhere_AsksForAValueInTheMetadataOfThisDocument`: a key that is set in no file is
  reported at the metadata place of the document with "give it a value in the metadata of this document (the location
  of this message)", and a list index below an existing `approver: []` at that key with the earlier words "in the
  metadata (the location of this message)".
- `FieldTemplate_Expand_MissingFieldWithMetadataPlaceAndNoTemplateLine_NamesNoTemplate`: a template that has only a
  surface name and no line is still reported at the metadata place and the message names no template place.
- `FieldTemplate_Expand_UndefinedConstant_IsReportedAtTheTemplateWhenKnownAndAtTheMetadataOtherwise`: an undefined
  `{theme.company}` is reported at the template (theme file and line) when the template place is given, since the
  metadata is not what is missing, and at the metadata place otherwise.
- `FieldTemplate_Expand_MissingFieldWithoutMetadataPlace_KeepsTheCallerSourceAndLine`: a context that does not know the
  place of the metadata reports at the source and the line the caller gave, as before.
- `FieldTemplate_Expand_MissingFieldsCollector_ListsTheFieldsWithoutValueButNotTheOnesOfALeftOutGroup`
  (`PrintMark-FieldTemplate-MissingFieldLocation`): with a collector in the context, a field without a value and an
  undefined theme constant are listed in the order written (`rev`, `theme.nothing`, `author.0.email`), a default
  (`{kept|x}`) and the field of a conditional group that is left out are not, and the place for a field is the
  nearest key that exists (line 4 of the front matter for `author.0.email`, line 3 for a wildcard below `author`, line 2
  for `title.x`) else the place of the metadata.
- `FieldTemplate_Expand_BadSyntax_IsPm0016ErrorWithEmptyExpansion`: an unclosed field, a stray closing brace, an empty
  name, and an empty path segment are each reported as one error with the bad-field code, and the text around them is
  still expanded (the malformed part expands to nothing).
- `FieldTemplate_Expand_WildcardOfOnlyEmptyValues_IsDeliberateAndSilent`: a wildcard path whose matched values are all
  deliberately empty expands to nothing without a report, and a default applies to it.
- `FieldTemplate_Expand_WildcardMatchingNothingOrMixed_ReportsOnlyTheMissing`: a wildcard that matches nothing is
  reported as a missing field, and one that mixes empty and filled values joins the filled ones.
- `FieldTemplate_Expand_BadListIndex_IsMissingFieldAndExpandsToNothing`: a negative, out-of-range, or non-numeric list
  index does not throw: the field expands to nothing and is reported as missing.
- `FieldTemplate_Expand_NullArguments_ThrowArgumentNullException`: a missing template, context, or list of diagnostics
  is rejected.

##### Part and page fields

- `FieldTemplate_Expand_LateContext_SuppliesLateFieldsAndPartFields`: a derived context supplies the page and the number
  of pages, and the part fields are static.
- `FieldTemplate_Expand_EveryLateField_IsSuppliedByTheContext`: all eight late field names are answered by the context.
- `FieldTemplate_Expand_LateFieldName_TakesPrecedenceOverMetadata`: a metadata key named like a page field does not
  replace it.
- `FieldTemplate_Expand_LateFieldInStaticContext_IsPm0016`: each of the eight late fields (page, page number, pages,
  total pages, section, section number, physical page, and part) is an error where the pages are not known, and expands
  to nothing.
- `FieldTemplate_Context_Defaults_HaveNoPartFieldsAndAreNotStrict`: a context made without part fields has none, is not
  strict, and knows no late field.

##### Theme constants

- `FieldTemplate_Expand_ThemeConstant_ExpandsWithDefaultAndLiteralBraces`: `{theme.name}` expands to the constant of the
  context, a default is ignored when the constant has a value, and doubled braces around it stay literal.
- `FieldTemplate_Expand_EmptyConstant_IsSilentAndTakesTheDefault`: a constant that is an empty text expands to nothing
  without a report, and a default applies to it.
- `FieldTemplate_Expand_ConstantValueWithBraces_IsNotReExpanded`: a constant whose value contains `{title}` expands to
  that text as written, not to the title.
- `FieldTemplate_Expand_ConstantWithFilter_FilterAppliesToValue`: the filter of the caller cleans the value of the
  constant and not the text around it.
- `FieldTemplate_Expand_ThemePrefix_NeverReadsMetadataAndWarnsWhenShadowed`: a `theme.` name is never read from the
  metadata, and when the metadata has a value at the same path the expansion gives the constant and one bad-field
  warning (`PM0016`).
- `FieldTemplate_Expand_BareThemeKey_StillReadsMetadata`: a metadata key named `theme` is still read as `{theme}`, and
  no constant answers it.
- `FieldTemplate_Expand_MissingThemeConstant_ReportsPm0015InfoOrWarningWhenStrict`: an undefined constant expands to
  nothing with a missing-field diagnostic (information, a warning when strict) with the source and line, and the
  message names the constant.

##### Spans

- `FieldTemplate_SplitSpans_NoMarker_IsOnePieceOfTheWholeTemplate` (`PrintMark-FieldTemplate-SplitSpans-Whole`): a
  template with fields, a lone bracket, and doubled braces and an empty template are each one piece of the whole text
  without a class.
- `FieldTemplate_SplitSpans_NullTemplate_ThrowsArgumentNullException`
  (`PrintMark-FieldTemplate-SplitSpans-NullTemplate`): a null template is rejected.
- `FieldTemplate_SplitSpans_SpansAndFields_AreSplitBeforeExpansion` (`PrintMark-FieldTemplate-SplitSpans`): a template
  with a label, a field, a field inside a span, and a span that follows one directly is cut into five pieces with their
  classes and unexpanded fields, doubled braces stay in their piece, and expanding the pieces gives the text with the
  fields filled in and no diagnostic.
- `FieldTemplate_SplitSpans_ValueThatHoldsAMarker_StaysPlainText` (`PrintMark-FieldTemplate-SplitSpans`): a metadata
  value that holds a marker is expanded as text and the template `{title}` is one piece, so a value never writes a span.
- `FieldTemplate_SplitSpans_UnmatchedBracketsAndEmptySpan_StayLiteral` (`PrintMark-FieldTemplate-SplitSpans-Unmatched`):
  a marker without an opener, an opener without a marker, and an empty span each stay one piece of text.
- `FieldTemplate_SplitSpans_InvalidClass_StaysLiteral` (`PrintMark-FieldTemplate-SplitSpans-ClassGrammar`): a class that
  starts with a digit, is empty, or has a space stays text, and a class with underscores, hyphens, and digits is a span.
- `FieldTemplate_SplitSpans_BracketInAFieldAndDoubledBraces_StayText` (`PrintMark-FieldTemplate-SplitSpans-Escapes`): a
  bracket in the default of a field and a marker behind a doubled brace each stay one piece of text.
- `FieldTemplate_SplitSpans_ClosestOpenBracket_TakesTheMarker` (`PrintMark-FieldTemplate-SplitSpans-Nesting`): in
  `[a [b]{.x} c` the text `[a `, the span `b`, and the text ` c` are three pieces.
- `FieldTemplate_SplitSpans_ClassNames_FollowTheGrammar` (`PrintMark-FieldTemplate-SplitSpans-ClassGrammar`): `label`,
  `A`, and `a_b-9` are class names, and the empty text, `9a`, `-a`, `a b`, and `a.b` are not.
- `FieldTemplate_SplitSpans_SpanInsideGroup_IsFound` (`PrintMark-FieldTemplate-SplitSpans-Groups`): the opener of a
  conditional group is not an opaque field, so a span inside a group is cut out.
- `FieldTemplate_FieldNames_FieldsGroupsAndMarkers_ListsOnlyFields` (`PrintMark-FieldTemplate-FieldNames`): the fields
  of a template are listed in order with their defaults (the name before the bar, trimmed), also those inside
  conditional groups, while literal braces, the opener and the end of a group, a character style marker, an expression
  the caller accepts as not a field, and an unclosed brace list nothing; an empty template lists nothing and a null
  template is rejected.
- `FieldTemplate_FieldNames_Widths_ListsTheNameTheWidthAndTheAlignment` (`PrintMark-FieldTemplate-Widths`,
  `PrintMark-FieldTemplate-WidthAlign`): with widths on, the fields `{group:60pt}`, `{role:30pt}` inside a group,
  `{x:5pt|d}`, `{y:|}` (an empty width), and `{a.b:12ch | none}` are listed without the width, each with the text of
  the width, `{c:20pt:right}`, `{d:20pt:Center|e}`, and `{e:20pt:}` are listed with the text of the alignment
  (`right`, `Center`, and an empty one), while a gap, a line token, and a doubled brace list nothing; with widths off
  `{a:b}`, `{c:d|e}`, and `{f:g:h}` are fields named `a:b`, `c:d`, and `f:g:h`.
- `FieldTemplate_SplitWidth_SplitsAtTheFirstColon` (`PrintMark-FieldTemplate-Widths`,
  `PrintMark-FieldTemplate-WidthAlign`): `group:60pt` splits into `group` and `60pt`, white space is trimmed,
  `group:80pt:right` splits into `group`, `80pt`, and `right`, `a:b:c` splits into `a`, `b`, and `c` and `a:b:c:d` keeps
  `c:d` as the alignment, `name:80pt:` has an empty alignment, `name:` has an empty width and no alignment,
  `name::right` has an empty width, `name` has none, and a null name is rejected.
- `FieldTemplate_Expand_Widths_StripTheWidthFromTheName` (`PrintMark-FieldTemplate-Widths`): with widths on
  `{title:60pt}`, `{missing:5pt|d}`, and a group with `{author:10ch}` expand as the fields without the widths and a
  group with an unset field is left out; with widths off `{title:60pt}` is a missing field of that name.
- `FieldTemplate_Expand_Widths_StripTheAlignmentFromTheName` (`PrintMark-FieldTemplate-WidthAlign`): with widths on
  `{title:80pt:right}`, `{missing:5pt:center|d}`, a group with `{author:10ch:left}`, and `{title:80pt:bogus}` expand as
  the fields without the widths and the alignments, with no report (the word is checked by the layout of the row).
- `FieldTemplate_ResolveGroups_Widths_DecideByTheNameWithoutTheWidth` (`PrintMark-FieldTemplate-Widths`): a group with
  `{role:40pt}` stays when `role` has a value and goes when `company` has none, a group of a gap and a line token has
  no field and stays, and without the option the width makes a different, unset field and the group goes.
- `FieldTemplate_ResolveGroups_SpanInsideGroup_IsKeptOrDroppedWithTheGroup`
  (`PrintMark-FieldTemplate-SplitSpans-Groups`): a span in a group that stays is kept with its marker, and a group
  without a value takes its span along, with no report.

##### Conditional groups

- `FieldTemplate_Expand_GroupAllFieldsEmpty_OmitsWholeGroup` (`PrintMark-FieldTemplate-ConditionalGroups`): the group
  and its literal text are left out when its only field is not set, and no missing-field report is made.
- `FieldTemplate_Expand_GroupAnyFieldSet_RendersWithLiteralsAndWhitespaceAsWritten`
  (`PrintMark-FieldTemplate-ConditionalGroups`): a group with a value is written with its literal text, and the
  white space after the opener and before the closer is kept.
- `FieldTemplate_Expand_GroupWithDefaults_DefaultDecidesEmptiness` (`PrintMark-FieldTemplate-ConditionalGroups`): a
  field with a default that is not empty is never empty, an empty default and a deliberately empty value are.
- `FieldTemplate_Expand_GroupSeveralFields_AnyNonEmptyRenders` (`PrintMark-FieldTemplate-ConditionalGroups`): one field
  with a value keeps the whole group, and a group whose fields are all empty is left out.
- `FieldTemplate_Expand_GroupWithLateField_PageContextAndStaticContext` (`PrintMark-FieldTemplate-ConditionalGroups`): a
  late field of a derived context decides a group, and in the static context it is one bad-field error and the group
  is left out.
- `FieldTemplate_Expand_GroupWithFilter_FiltersValuesNotLiterals` (`PrintMark-FieldTemplate-ConditionalGroups`): the
  filter of the caller changes the values and not the literal text of a group, and does not decide its emptiness.
- `FieldTemplate_Expand_GroupWithoutFields_AlwaysRendersAndReportsNothing`
  (`PrintMark-FieldTemplate-ConditionalGroups-Edge`): a group with no field is written and nothing is reported.
- `FieldTemplate_Expand_EscapesAndLeftToRightRule_AreFollowed` (`PrintMark-FieldTemplate-ConditionalGroups-Edge`): a
  doubled opening brace before a question mark is literal text, doubled braces inside a group are literal braces, and a
  closing brace pair after a field leaves the group open (reported as never closed).
- `FieldTemplate_ResolveGroups_IsIdempotentAndTokenPredicateSkipsLineTokens`
  (`PrintMark-FieldTemplate-ConditionalGroups-Edge`): resolving a resolved template changes nothing, an escaped opener
  stays, and an expression that the caller says is not a field does not count as a field of a group.
- `FieldTemplate_Expand_NestedGroup_IsPm0016Error` (`PrintMark-FieldTemplate-ConditionalGroups-Diagnostics`): a group
  inside a group is one bad-field error and the outer group is left out.
- `FieldTemplate_Expand_UnclosedGroup_IsPm0016Error` (`PrintMark-FieldTemplate-ConditionalGroups-Diagnostics`): a group
  that is never closed is one bad-field error and is left out.
- `FieldTemplate_Expand_StrayBraceNextToGroup_StillPm0016` (`PrintMark-FieldTemplate-ConditionalGroups-Diagnostics`): a
  closing brace outside any group is still the old error.
- `FieldTemplate_Expand_RenderedGroupWithMissingField_ReportsMissingFieldAsBefore`
  (`PrintMark-FieldTemplate-ConditionalGroups-Diagnostics`): a missing field in a group that is written is reported as
  information (a warning when strict).
- `FieldTemplate_Expand_OmittedGroupWithBadField_ReportsTheBadFieldOnce`
  (`PrintMark-FieldTemplate-ConditionalGroups-Diagnostics`): a malformed field of a group that is left out is reported
  once.
