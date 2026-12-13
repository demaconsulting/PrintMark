package PrintMarkTool_CliSubsystem {
    public import PrintMarkTool_Context::*;
    public import PrintMarkTool_HelpCommand::*;
    public import PrintMarkTool_CompileCommand::*;
    public import PrintMarkTool_FileIdentity::*;
    private import SoftwareItemMetadata::*;

    part def CliSubsystem {
        doc /* Command-line argument parsing, output-channel management, exit-code tracking, the built-in help command, and the compile command that turns the Markdown files into the PDF file. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Cli/CliSubsystemTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli.yaml");
        }

        part context : Context;
        part helpCommand : HelpCommand;
        part compileCommand : CompileCommand;
        part fileIdentity : FileIdentity;
    }
}
