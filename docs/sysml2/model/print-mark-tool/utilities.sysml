package PrintMarkTool_UtilitiesSubsystem {
    public import PrintMarkTool_PathHelpers::*;
    private import SoftwareItemMetadata::*;

    part def UtilitiesSubsystem {
        doc /* Shared, independently testable helper functions used by other subsystems. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Utilities/UtilitiesSubsystemTests.cs");
            designFiles = ("docs/design/print-mark-tool/utilities.md");
            verificationFiles = ("docs/verification/print-mark-tool/utilities.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/utilities.yaml");
        }

        part pathHelpers : PathHelpers;
    }
}
