package PrintMarkTool_FileIdentity {
    private import SoftwareItemMetadata::*;

    part def FileIdentity {
        doc /* File identity: decides whether two file names reach the same file, resolving links on every folder of the path and letter case where the volume ignores it, so that no output replaces or truncates an input. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Cli/FileIdentity.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Cli/FileIdentityTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/file-identity.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/file-identity.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/file-identity.yaml");
        }
    }
}
