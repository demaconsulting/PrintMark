## HelpCards Verification

This document provides the verification evidence for the HelpCards runtime OTS software item. Requirements for this OTS
item are defined in the HelpCards OTS Software Requirements document (`docs/reqstream/ots/help-cards.yaml`).

### Required Functionality

HelpCards (`PrintMark-OTS-HelpCards-Cli` and `PrintMark-OTS-HelpCards-Testing`) shall answer the help command of the
tool from the cards embedded in the tool assembly, and report card defects and example results to the tests of the tool.

### Verification Approach

HelpCards is a runtime library of the tool with no self-validation mode, so it is verified by integration test evidence
from the tests of the tool (the project `DemaConsulting.PrintMark.Tool.Tests`), not by `test/OtsSoftwareTests/`, which
holds the tests of the runtime OTS items of the library. The tests use the real package and the cards embedded in the
tool assembly; nothing is mocked.

### Test Environment

No setup beyond the standard test runner. The system test runs the built tool in a scratch folder with a unique name in
the temporary folder of the operating system and deletes it afterwards.

### Acceptance Criteria

All scenarios below pass on every target framework. A help verb that does not print the topic index, a card that the
validator rejects, or a command example whose exit code or output differs from what its card states is a failure.

### Test Scenarios

**Help Command**: The help verb is answered from the embedded cards, in-process and by the built tool, and its topic
index prints the `Help topics (printmark help <topic>):` header with an `id  description` row for every root topic. This
scenario is tested by `HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero` and
`PrintMarkTool_HelpTopics_HelpVerb_ListsTopics`.

**Test Helpers**: The validator accepts the shipped cards, and the example runner runs every command example against the
built tool. This scenario is tested by `HelpCommand_CreateOptions_ShippedCatalog_PassesValidation` and
`PrintMarkTool_HelpExamples_AllCommandExamples_GiveStatedResults`.
