package PrintMarkTool_PathHelpers {
    private import SoftwareItemMetadata::*;

    part def PathHelpers {
        doc /* Safe path-combination utility guarding against path traversal, and creation of the parent directory of an output file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Utilities/PathHelpers.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Utilities/PathHelpersTests.cs");
            designFiles = ("docs/design/print-mark-tool/utilities/path-helpers.md");
            verificationFiles = ("docs/verification/print-mark-tool/utilities/path-helpers.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/utilities/path-helpers.yaml");
        }
    }
}
