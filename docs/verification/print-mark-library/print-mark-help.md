## PrintMarkHelp Verification

This document describes the unit-level verification strategy for the `PrintMarkHelp` unit.

### Verification Approach

The unit is verified by unit tests in `Help/PrintMarkHelpTests.cs`, `Help/PrintMarkHelpDiagnosticsTests.cs`,
`Help/PrintMarkHelpExampleTests.cs`, `Help/PrintMarkHelpThemeKeyTests.cs` (with its helper
`Help/ThemeKeyCoverage.cs`), and `Help/PrintMarkHelpThemeFactTests.cs`, and by the system tests in
`PrintMarkLibraryHelpTests.cs`, which use only the public API.
The tests use the real embedded cards, the real HelpCards package (its catalog, validator, and example saving), and the
real compiler; nothing is mocked. A host is simulated with a source that is held in memory (`HelpSource.FromFiles`) and
that imports the source of the library. The check that the cards are true works on three levels: the validator (sizes,
summaries, lines, links, tokens, tags, roots, and a rule of the product that forbids command-line text), the comparison
of the diagnostic codes in the cards with the constants of the compiler (by reflection), and the compilation of every
complete example in strict mode. Each of these checks has a negative control that proves that it can fail: a card text
without a code, a card text with an invented code, text with a command word or an option, and examples that are
defective in three different ways. The completeness of the theme cards is checked against the key table of the theme
binder (`ThemeKeys`): the check derives what every key needs from the table, so a key that is added there must be shown
and explained in a card, and its negative controls prove that an invented key, a key at the wrong place, a key that the
text does not name, and a doctored set are each reported. The check reports the two halves apart (`CheckShown` and
`CheckExplained`), so that the requirement of the examples and the requirement of the explanation each have their own
tests. A key that the binder accepts only to report a later release (`content.columns`) cannot be in an example theme
that loads without a problem; it is exempt from the example half and must be named in the text of some theme card, and
a test with a negative control (the cards without its explanation, and the set without the mark) proves both. The
coverage check proves that a key is present and placed, not that its card is true, so
`Help/PrintMarkHelpThemeFactTests.cs` reads the statements that authors rely on (the range and the default of a number,
what a setting controls) from the text of the cards and compares each with the behavior of the real binder, the
built-in theme, and the compiler; a card that states a false range or default fails.

### Test Environment

The tests use scratch folders with unique names in the temporary folder of the operating system for the files of the
examples, and delete them afterwards. The fixed creation date of every compilation keeps the output independent of the
clock. No other setup is needed beyond the standard test runner.

### Acceptance Criteria

All scenarios below pass on every target framework. A card that the validator reports (also as a warning), a root that
is missing from or extra in the list, a tag outside the vocabulary or a card without a scope tag, a link or see-also
entry that points nowhere or at a card that a view hides, a diagnostic code that is missing from the card of the codes
or that a card names without the compiler defining it, command-line text in a card, a token that differs from its
constant, an example that does not compile in strict mode or whose bytes change between two compilations, a
defective example that the harness does not report, a theme key that no example shows at its place (apart from a key
that is accepted only to report a later release), a key that the card showing it does not name (or that no theme card
names, for a later-release key), a card that states a range, a default, or an effect of a theme key that differs from
the behavior of the binder or the compiler, an example theme that does not bind without a problem, and a negative
control of the key check or of the fact check that does not fail are failures.

### Test Scenarios

#### Source, roots, and tags

- `PrintMarkHelp_Source_LoadsEmbeddedCardsAndNamesTheSource`: a catalog of the source alone has cards, all from the
  source `printmark-library`.
- `PrintMarkHelp_Catalog_HasTheRootsInOrder`: the roots of the catalog, which the source file `_source.md` orders, and
  the constant `RootIds` are the same list in the same order, no root is listed twice, and every root has no parent.
- `PrintMarkHelp_Catalog_IsThreadSafeAndTheSameInstance`: sixteen threads reading `Catalog` get the one instance.
- `PrintMarkHelp_Configure_AppliesTheTagVocabulary`: a host card with a tag outside the vocabulary fails with the rule
  `tag-unknown`, and a host card with only an area tag fails with `tag-required`.
- `PrintMarkHelp_Configure_NullBuilder_Throws`: a null builder is rejected with the name of the parameter, and the
  builder of a catalog is returned so that a host can go on.
- `PrintMarkHelp_FilteredView_NeverPointsAtAHiddenCard`: for four filters, no card of the view has a see-also entry or a
  body link that names a card the view hides.
- `PrintMarkHelp_Tokens_AreTheCodeConstants`: every token equals its constant formatted with the invariant culture and
  no separators, there is no other token, and the card of the limits shows every value.

#### Structure and composition

- `PrintMarkHelp_Catalog_EveryCardResolvesByItsPathAndRendersAsTextAndJson`: every card is found by its id and renders
  as text, as Markdown, and as one JSON object.
- `PrintMarkHelp_Catalog_StructureAndLinks`: ids are unique, parents and children exist, see-also entries resolve, a
  card lists its children, every card has a scope tag from the vocabulary and no command example, every card apart from
  those that only tabulate codes and limits has a complete example, the trees carry their area tag, and every tag of the
  vocabulary is used.
- `PrintMarkHelp_HostSource_OverlayAndOwnCardAreLayeredOnLibraryCards`: a host that imports the library adds an overlay
  and a root: the roots are the library roots and then the host root, and the overlay example and text join the card.
- `PrintMarkHelp_HostSource_BrokenLink_FailsWithFileAndLine`: a host card with a link to a missing card fails the
  catalog with the rule `link-target`, the file name, and the line of the link.
- `PrintMarkHelp_Catalog_ListSearchAndRender_WorkAsDocumented`: the operations that the namespace documentation shows
  are run: the roots equal `RootIds`, `Find("errors/codes")` returns the card and an unknown id returns null, `Search`
  finds the card about signatures first within the maximum with a title, a summary, and a positive score, the card
  renders as text, Markdown, and valid JSON, `Filter` keeps only cards with the include tag and none with the exclude
  tag, a host card that links by local id composes with the library (the roots are the library roots and then the root
  of the host) and renders, and a host source that does not import the library and links by `printmark-library:project`
  composes as well.
- `PrintMarkHelp_LibraryCards_PassTheStrictValidation`: the composition of a host, with the expected roots, passes with
  the limits of 6000 characters for a card, 3500 for a root with children, 100 and 80 for a summary, 120 for a line, the
  rule that forbids command-line text, and warnings as errors.

#### Diagnostic codes

- `PrintMarkHelp_ErrorCodes_EveryDiagnosticCodeIsDocumented`: the compiler defines 54 codes, `PM0001` to `PM0046`,
  `PM0050` to `PM0057`, the catalog lists the same codes in the same order, and the card `errors/codes` names every one
  and no other.
- `PrintMarkHelp_ErrorCodes_CardMatchesTheDiagnosticCatalog` (`PrintMark-PrintMarkHelp-ErrorCodesCatalog`): the card has
  exactly one row for each catalog entry; the level of the row starts with the default severity of the code (or
  `Not raised` for the retired `PM0008`); a code whose default severity is Warning says `Error in strict` exactly
  when the entry says that strict mode escalates it; and the card says that codes are never renumbered or reused.
- `PrintMarkHelp_ErrorCodes_CatalogCheckFindsARowThatDisagrees`: with the strict marker removed from the row of
  `PM0006`, the row no longer agrees with the entry (the negative control of the comparison).
- `PrintMarkHelp_ErrorCodes_CheckFindsAMissingCode`: the comparison reports `PM0007` when the card text lacks it and
  `PM0099` when the text names it without a constant.
- `PrintMarkHelp_ErrorCodes_NoCardNamesAnUnknownCode`: no title, summary, body, or example (name, file name,
  description, content, or expected output) of any card names a code that the compiler does not define.
- `PrintMarkHelp_ErrorCodes_ScanFindsAnInventedCodeInEveryField`: the scan of that text finds an invented code
  placed in the title, the summary, the body, the description of an example, or the content of an example (the
  negative controls).
- `PrintMarkHelp_StrictCard_NamesEveryCodeThatStrictModeMakesAnError` (`PrintMark-PrintMarkHelp-StrictSeverity`): one
  warning of every defined code is given to the strict step of the compiler (`PrintMarkCompiler.ApplyStrictToLayout`),
  and the codes whose warning becomes an error (including `PM0035`, `PM0038`, `PM0044`, `PM0045`, and `PM0052`) are each
  named in the section "What becomes an error" of the card `errors/strict` and have the severity "Error in strict" in
  their row of the card `errors/codes`, so that the cards follow the compiler and not a copy of its list.
- `PrintMarkHelp_StrictCard_InformationStaysInformation`: a note of `PM0046` stays information after the strict step and
  is not among the escalated codes, the card `errors/strict` lists it under what stays as it is, and its row in the card
  `errors/codes` has the severity Info and never "Error in strict".
- `PrintMarkHelp_StrictCard_CheckFindsACodeThatTheCardLeavesOut`: with `PM0045` hidden in the section, the comparison
  reports exactly `PM0045` (the negative control).

#### Command-line text

- `PrintMarkHelp_LibraryCards_HaveNoCommandLineText`: the rule finds nothing in the cards of the library.
- `PrintMarkHelp_CommandLineTextScan_FindsWhatItLooksFor`: the tool name as a command and an option (including a
  one-character option such as `--x`) are found; the file
  name `printmark.yaml`, the key `printmark: 1`, the name `printmark-theme`, a rule, an arrow, and `PrintMark` are not.
- `PrintMarkHelp_CommandLineTextRule_CardWithCommandText_ReportsEveryFinding`: a card with a command example, a command
  word, and an option in a source example gets one error for each.

#### Examples

- `PrintMarkHelp_SourceExamples_CompileWithoutErrorsOrWarnings`: for each card that has files, the files are saved, the
  project (`printmark.yaml`, a Pandoc `definition.yaml`, or else the Markdown files) is loaded and compiled in strict
  mode, and the diagnostics have nothing above information and the file has at least one page; every code that the
  diagnostics carry is in the `DiagnosticCatalog`.
- `PrintMarkHelp_SourceExamples_AreComplete`: every source example has a file name and content, the names are unique in
  a card, and every YAML example is read by the YAML reader without a diagnostic.
- `PrintMarkHelp_ExampleHarness_DefectiveExamples_AreReported`: a project with the version 2 is an error and is not
  compiled, a document with an HTML block gives `PM0003`, and a document with an undefined span class gives `PM0036`;
  all their codes are in the catalog.
- `PrintMarkHelp_SourceExamples_CompileDeterministically`: the same card compiled twice gives the same bytes.

#### Theme keys

- `PrintMarkHelp_ThemeKeys_EveryAcceptedKeyIsShownByAnExample` (`PrintMark-PrintMarkHelp-ThemeKeyCoverage`): for every
  key of every set of the key table of the theme binder (and, for a page layer, every kind of layer), an example theme
  of a card has the key at the place of the set; a key that is accepted only to report a later release is exempt. A
  failure names each place and key.
- `PrintMarkHelp_ThemeKeys_CheckFindsAKeyThatNoExampleShows` (`PrintMark-PrintMarkHelp-ThemeKeyCoverage`): the table
  with the invented key `zz-invented` added to the table style is reported for exactly that key, as shown by no example.
- `PrintMarkHelp_ThemeKeys_CheckFindsAKeyAtTheWrongPlace` (`PrintMark-PrintMarkHelp-ThemeKeyCoverage`): a card with the
  key `header-fill` under the quote style does not document the key of the table style, and the same card with the key
  under the table style does.
- `PrintMarkHelp_ThemeKeys_CheckFindsADoctoredKeySet` (`PrintMark-PrintMarkHelp-ThemeKeyCoverage`): the typography set
  with a misspelled key is reported for exactly that key, and the same set at a misspelled place is reported for every
  one of its keys.
- `PrintMarkHelp_ThemeKeys_EveryAcceptedKeyIsExplainedInTheCardThatShowsIt`
  (`PrintMark-PrintMarkHelp-ThemeKeyExplanation`): for every key of every set, the card whose example shows the key
  names it in an inline code span of its text, and a later-release key is named in the text of a theme card.
- `PrintMarkHelp_ThemeKeys_CheckFindsAKeyThatNoProseExplains` (`PrintMark-PrintMarkHelp-ThemeKeyExplanation`): the real
  cards with the backticks of `max-pixel-width` removed are reported for exactly that key, as not named in an inline
  code span, and a map of keys in one span (`{dpi, max-height: 1}`) explains each of its members.
- `PrintMarkHelp_ThemeKeys_LaterFeatureKeyNeedsNoExampleButIsNamedInTheText` (`PrintMark-PrintMarkHelp-ThemeKeyCoverage`
  and `PrintMark-PrintMarkHelp-ThemeKeyExplanation`): the key `content.columns` is marked as a later feature, no card
  shows it, and the real cards pass both checks for it. The cards without the explanations of `columns` are reported
  for exactly that key, as not named in any theme card; the same set without the mark is reported as shown by no
  example.
- `PrintMarkHelp_ThemeKeys_LaterFeatureKeyIsNotExplainedByACardOutsideTheTheme`
  (`PrintMark-PrintMarkHelp-ThemeKeyExplanation`): with the explanations of `columns` removed from the theme cards, a
  card of another subject (`project/pandoc`) that names `columns` in a code span does not explain the key and the key is
  reported, while a child of the theme card that names it does.
- `PrintMarkHelp_ThemeKeys_EveryThemeExampleBindsWithoutProblems` (`PrintMark-PrintMarkHelp-ThemeExamples`): every
  example theme of every card (a source example or a snippet) is read and bound on top of the built-in theme, and
  nothing above information is reported; this holds the snippets that cannot be compiled (fonts, the pictures of a
  background and of an image layer, and the line connector of the contents page) to the same standard as the compiled
  ones.
- `PrintMarkHelpThemeFacts_Numbers_RangesAndDefaultsOfTheCardsAreThoseOfTheBinder`
  (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): for twelve numeric keys (the size and scale of inline code, the gaps of the
  signers and rows, the width of a column, the row height, the inset of the empty text, and the width, inset, bottom
  gap, length, and drop of the signing line), the range and the default that the bullet of the card states are read from
  the text; the least and the largest value are accepted and applied, a value a little outside either end is one
  `PM0012` error that leaves the default, and the default is that of an empty theme.
- `PrintMarkHelpThemeFacts_Numbers_AFalseRangeOrDefaultIsReported` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): a
  statement with a range that is too wide, one that is too narrow, and a wrong default are each reported.
- `PrintMarkHelpThemeFacts_InlineCode_DefaultsAndTheExclusionOfSizeAndScale` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`):
  the built-in inline code style has the scale 0.9, no size, color, or panel, and the family of the code style, as the
  card states, and a size with a scale is one error that applies neither.
- `PrintMarkHelpThemeFacts_CodeNumber_NumbersTheCaptionAndNotTheLines` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the
  card of the code style states the built-in defaults of `number`, `label`, and `line-number-color`; compiled, the
  theme with `number: true` prints `Listing 1: Count trees` and `number: false` prints the caption without the number,
  and a fence with `line-numbers` still differs from one without it when the theme does not number the caption.
- `PrintMarkHelpThemeFacts_ShowEmpty_AppliesToThemeGroupsAndNotToNamedGroups` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`):
  a signatory part without `groups` leaves the empty `reviewers` group out (its `show-empty` is off), a part that names
  `groups: [reviewers]` prints it, and the cards say so.
- `PrintMarkHelpThemeFacts_TypographyKeys_AreNotSharedByEveryStyle` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the
  styles that the card says share the text and block keys accept them; `code`, `table`, and `caption` accept the text
  keys, and none of the styles with key sets of their own accepts the block keys; `quote`, `list`, `rule`, `link`, and
  `figure` report `font` as unknown; the styles of the contents levels accept `indent` and the body does not.
- `PrintMarkHelpThemeFacts_TypographyBreakTokens_TrueBreaksAndFalseIsTheDefault`
  (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the card says that `break-tokens: true` lets a word wider than a line break
  and that `false` is the default (and not the reverse), the built-in theme has it off, and a theme sets it both ways
  without a report.
- `PrintMarkHelpThemeFacts_SignatoryRowWidths_ValidWidthsCompileAndBadOnesArePM0016`
  (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the signatory details card names the units, the limits of the width
  parser, the wrapping, and `PM0016`, and the signatories card points to it; a strict stacked signatory part with every
  width that the card shows as valid compiles without a report, and each width that it shows as not valid is one
  `PM0016`, a warning in a lax build and an error in a strict one, with the signer still printed.
- `PrintMarkHelpThemeFacts_SignatoryRowAlign_ValidWordsCompileAndBadOnesArePM0016`
  (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the signatory details card shows `{group:80pt:right}` and the misspelled
  `{group:80pt:middle}`, names `left`, `center`, and `right`, that `left` is the default, that wrapped text is aligned
  line by line, and `PM0016` for another word; a strict stacked signatory part with alignments of every kind compiles
  without a report, and each word that is not valid (`middle`, `justify`, nothing) is one `PM0016`, a warning in a lax
  build and an error in a strict one, with the signer still printed.
- `PrintMarkHelpThemeFacts_TitleStyles_ChainsAreAsTheCardsState` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the headings
  card names the five title styles and says that `revisions-title` and `signatories-title` start from `h1`, that
  `list-title` starts from `toc-title`, that the two per-list titles start from `list-title`, that a theme that sets
  only `toc-title` styles the lists too, and that the title stays a level-1 heading; the binder reads every name without
  a report, each style starts from the one the card says, and with only `toc-title` the list titles are the contents
  title.
- `PrintMarkHelpThemeFacts_TableAlignment_KeysAndPrecedenceAreAsTheCardStates`
  (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the tables card names `header-align` and `align` with the three words and
  says that a column the Markdown aligns keeps its alignment for the data, that `align` aligns the other columns and
  they are left without it, that `header-align` aligns every header cell, that a header cell without it follows its
  column, that the revision history and the signer table take both keys, and that `align: justify` is `PM0012`; the
  binder leaves both keys unset by default, reads the words without a report, and reports another word as `PM0012`.
- `PrintMarkHelpThemeFacts_HeadingSuffix_KeyAndReachAreAsTheCardStates` (`PrintMark-PrintMarkHelp-ThemeKeyFacts`): the
  headings card names `suffix` as a list of text with one entry for each level printed after the number of that level,
  says that it is never put before the next number, that a shorter list gives no text to the missing levels, that it
  shows in the heading, the contents entry, and the bookmark but not in a reference ("Section 1"), and that appendix
  numbers take it; the binder leaves it unset by default, reads the list of the card without a report, and reports a
  text instead of a list as `PM0012`.

#### System tests through the public API

- `PrintMarkLibrary_Help_Catalog_TeachesProjectsMarkdownAndDiagnostics`: the cards `project`, `markdown/tables`,
  `errors/codes`, and `metadata/fields` exist and carry the facts that matter, and the roots are the list.
- `PrintMarkLibrary_Help_HostCatalog_ComposesLibraryAndHostCards`: a host card links to a library card, and a view by
  tags hides the cards of hosting.
- `PrintMarkLibrary_Help_Examples_CompileThroughThePublicCompiler`: the project of the card `project` is saved, loaded
  strictly, and compiled through the public loader and compiler into a PDF file with at least three pages.
- `PrintMarkLibrary_Help_Cards_PassValidationWithTheClosedTagVocabulary`: the composition that a host creates passes the
  validation of HelpCards with warnings as errors, every card has a scope tag, and no tag is outside the vocabulary.
- `PrintMarkLibrary_Help_Examples_EveryCardCompilesStrictlyThroughThePublicCompiler`: the files of every card that shows
  files are loaded strictly and compiled through the public API without anything above information.
- `PrintMarkLibrary_Help_Codes_ReportedDiagnosticsAreDocumented`: the codes that a project with several kinds of problem
  reports are all named in the card `errors/codes`.
- `PrintMarkLibrary_Help_Cards_StateTheCodeValues`: the cards state the version line, the PDF/A level `a3u`, the last
  code, and the YAML limits (1048576 characters, 32 levels, 50000 nodes).
