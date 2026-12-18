## PrintMarkHelp Verification

This document describes the unit-level verification strategy for the `PrintMarkHelp` unit.

### Verification Approach

The unit is verified by unit tests in `Help/PrintMarkHelpTests.cs`, `Help/PrintMarkHelpDiagnosticsTests.cs`, and
`Help/PrintMarkHelpExampleTests.cs`, and `Help/PrintMarkHelpThemeKeyTests.cs` (with its helper
`Help/ThemeKeyCoverage.cs`), and by the system tests in `PrintMarkLibraryHelpTests.cs`, which use only the public API.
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
text does not name, and a doctored set are each reported.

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
defective example that the harness does not report, a theme key that no example shows at its place or that the card
showing it does not name, an example theme that does not bind without a problem, and a negative control of the key
check that does not fail are failures.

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

- `PrintMarkHelp_ErrorCodes_EveryDiagnosticCodeIsDocumented`: the compiler defines 36 codes, `PM0001` to `PM0036`, and
  the card `errors/codes` names every one and no other.
- `PrintMarkHelp_ErrorCodes_CheckFindsAMissingCode`: the comparison reports `PM0007` when the card text lacks it and
  `PM0099` when the text names it without a constant.
- `PrintMarkHelp_ErrorCodes_NoCardNamesAnUnknownCode`: no title, summary, body, or example (name, file name,
  description, content, or expected output) of any card names a code that the compiler does not define.
- `PrintMarkHelp_ErrorCodes_ScanFindsAnInventedCodeInEveryField`: the scan of that text finds an invented code
  placed in the title, the summary, the body, the description of an example, or the content of an example (the
  negative controls).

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
  mode, and the diagnostics have nothing above information and the file has at least one page.
- `PrintMarkHelp_SourceExamples_AreComplete`: every source example has a file name and content, the names are unique in
  a card, and every YAML example is read by the YAML reader without a diagnostic.
- `PrintMarkHelp_ExampleHarness_DefectiveExamples_AreReported`: a project with the version 2 is an error and is not
  compiled, a document with an HTML block gives `PM0003`, and a document with an undefined span class gives `PM0036`.
- `PrintMarkHelp_SourceExamples_CompileDeterministically`: the same card compiled twice gives the same bytes.

#### Theme keys

- `PrintMarkHelp_ThemeKeys_EveryAcceptedKeyIsShownByAnExampleAndExplained`: for every key of every set of the key table
  of the theme binder (and, for a page layer, every kind of layer), an example theme of a card has the key at the place
  of the set, and the card that shows it names the key in an inline code span of its text; a failure names each place
  and key and the cards that were searched.
- `PrintMarkHelp_ThemeKeys_CheckFindsAKeyThatNoExampleShows`: the table with the invented key `zz-invented` added to the
  table style is reported for exactly that key, as shown by no example.
- `PrintMarkHelp_ThemeKeys_CheckFindsAKeyAtTheWrongPlace`: a card with the key `header-fill` under the quote style does
  not document the key of the table style, and the same card with the key under the table style does.
- `PrintMarkHelp_ThemeKeys_CheckFindsAKeyThatNoProseExplains`: the real cards with the backticks of `max-pixel-width`
  removed are reported for exactly that key, as not named in an inline code span, and a map of keys in one span
  (`{dpi, max-height: 1}`) explains each of its members.
- `PrintMarkHelp_ThemeKeys_CheckFindsADoctoredKeySet`: the typography set with a misspelled key is reported for exactly
  that key, and the same set at a misspelled place is reported for every one of its keys.
- `PrintMarkHelp_ThemeKeys_EveryThemeExampleBindsWithoutProblems`: every example theme of every card (a source example
  or a snippet) is read and bound on top of the built-in theme, and nothing above information is reported; this holds
  the snippets that cannot be compiled (fonts, the pictures of a background and of an image layer, and the line
  connector of the contents page) to the same standard as the compiled ones.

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
