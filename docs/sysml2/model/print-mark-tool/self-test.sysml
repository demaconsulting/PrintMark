package PrintMarkTool_SelfTestSubsystem {
    public import PrintMarkTool_Validation::*;
    private import SoftwareItemMetadata::*;

    part def SelfTestSubsystem {
        doc /* Self-validation framework exercising the tool's own capabilities on demand. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/SelfTest/SelfTestSubsystemTests.cs");
            designFiles = ("docs/design/print-mark-tool/self-test.md");
            verificationFiles = ("docs/verification/print-mark-tool/self-test.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/self-test.yaml");
        }

        part validation : Validation;
    }
}
