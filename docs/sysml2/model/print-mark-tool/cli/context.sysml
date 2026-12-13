package PrintMarkTool_Context {
    private import SoftwareItemMetadata::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner for one tool invocation: holds the compile options, the output channels, and the exit code. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Cli/Context.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Cli/ContextTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/context.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/context.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/context.yaml");
        }

        // The log file is created under its parent directory with the path helpers, and it is checked against the
        // input files and the output file with the file identity unit before it is opened
        dependency Context to PrintMarkTool_PathHelpers::PathHelpers;
        dependency Context to PrintMarkTool_FileIdentity::FileIdentity;
    }
}
