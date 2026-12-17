## HelpCards Verification

This document provides the verification evidence for the HelpCards runtime OTS software item. Requirements for this OTS
item are defined in the HelpCards OTS Software Requirements document (`docs/reqstream/ots/help-cards.yaml`).

### Required Functionality

HelpCards (`PrintMark-OTS-HelpCards-Cli`, `PrintMark-OTS-HelpCards-Library`, `PrintMark-OTS-HelpCards-Testing`, and
`PrintMark-OTS-HelpCards-Examples`) shall answer the help command of the tool from the cards that the tool and the
library supply, merge the cards of the library with the overlays and cards of the tool, report card defects to the
tests of the library and of the tool, and report differences between the stated and the actual results of command
examples.

### Verification Approach

HelpCards is a runtime library of the library and the tool with no self-validation mode, so it is verified in two ways.
The tests in `test/OtsSoftwareTests/HelpCardsTests.cs` use the real package directly (not through the tool) with a small
set of cards that is held in memory: they answer the help verb and a topic from the cards, validate cards with and
without a defect, run a command example against results that match and results that differ from the stated ones, and
compose an imported library source with the overlay and the card of a host. The tests of the library (the project
`DemaConsulting.PrintMark.Tests`) and of the tool (the project `DemaConsulting.PrintMark.Tool.Tests`) additionally use
the real package with the cards embedded in the assemblies and the built tool as integration evidence. Nothing is
mocked.

### Test Environment

No setup beyond the standard test runner. The package tests use only in-memory cards. The system test of the tool runs
the built tool in a scratch folder with a unique name in the temporary folder of the operating system and deletes it
afterwards.

### Acceptance Criteria

All scenarios below pass on every target framework. A help verb that does not print the topic index, a card that the
validator rejects, a defective card that the validator does not report, or a command example whose exit code or output
differs from what its card states and is not reported is a failure.

### Test Scenarios

**Help Command** (`PrintMark-OTS-HelpCards-Cli`): The help verb is answered from the cards, and its topic index prints
the `Help topics (demo help <topic>):` header with the root topic and its summary; a topic name prints its card with the
tool name filled in; arguments that do not start with the verb are not a help command. This is proven with cards in
memory by `HelpCards_Cli_HelpVerbAndTopic_AreAnsweredFromTheCards`. The shipped cards are answered in-process and by the
built tool, with the `Help topics (printmark help <topic>):` header and an `id  description` row for every root topic,
as integration evidence by `HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero` and
`PrintMarkTool_HelpTopics_HelpVerb_ListsTopics`.

**Card Validation** (`PrintMark-OTS-HelpCards-Testing`): The validator reports no error for well-formed cards and an
error that names the tag for a card whose tag is not in the closed vocabulary
(`HelpCards_Validator_DefectiveCard_IsReportedAsAnError`). Each other kind of defect that the requirement names is
reported by its own rule, as an error that names the file of the card
(`HelpCards_Validator_StructureAndLinkDefects_AreReportedWithTheirRule`): front matter that is never closed (`syntax`),
a card without a summary (`key-missing`, which names the key), and a link to a card that does not exist (`link-target`,
which names the target). It accepts the shipped cards of the tool and of the library,
with warnings treated as errors, the expected set of topics, the limits for cards, and the tag vocabulary, as
integration evidence (`HelpCommand_CreateOptions_ShippedCatalog_PassesValidation` and
`PrintMarkHelp_LibraryCards_PassTheStrictValidation`).

**Composition** (`PrintMark-OTS-HelpCards-Library`): A source that imports a library source is added after it; the roots
keep the order of the sources, an overlay of the host adds a command example and text to a card of the library without
changing the rest of it, the command of the overlay finds the file that the library example saved, a card of the host
links to a card of the library by its local id, and the library source is valid on its own
(`HelpCards_Composition_ImportedLibrarySourceAndOverlay_AreMergedIntoOneCatalog`). The test reads the links of the body
of the host card through the link formatter of the catalog: the link to `build` resolves to the card `build` of the
library source, and a host card whose link names a card that no source has fails the catalog with the rule `link-target`
and the name of the host source. The same is shown with the real cards
of the library by `PrintMarkHelp_HostSource_OverlayAndOwnCardAreLayeredOnLibraryCards`.

**Example Results** (`PrintMark-OTS-HelpCards-Examples`): The example runner runs the command example of a card, reports
nothing when the exit code and output are the stated ones, and reports a problem for the exit code and one for the
missing output fragment when they differ: the rule `example-exit-code`, with the example, the actual exit code, and the
stated one, and the rule `example-output`, with the missing fragment and the actual output
(`HelpCards_ExampleRunner_ResultsDifferFromTheStatedOnes_AreReported`). It runs every command example of the shipped
cards against the built tool, and the exit code and output of each equal what its card states, as integration evidence
(`PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`).
