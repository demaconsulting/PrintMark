package PrintMarkTool_CompileCommand {
    private import SoftwareItemMetadata::*;

    part def CompileCommand {
        doc /* Compile command: checks the input and output files, builds the compile options from the context, runs the PrintMark library, reports its diagnostics, and writes the PDF file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Cli/CompileCommand.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Cli/CompileCommandTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/compile-command.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/compile-command.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/compile-command.yaml");
        }

        // The compilation runs in the library, the options and the output channels come from the context, the output
        // directory is created with the path helpers, whether two names reach the same file is decided by the file
        // identity unit, and the usage message names the tool
        dependency CompileCommand to PrintMarkLibrary_Compiler::Compiler;
        dependency CompileCommand to PrintMarkTool_Context::Context;
        dependency CompileCommand to PrintMarkTool_PathHelpers::PathHelpers;
        dependency CompileCommand to PrintMarkTool_FileIdentity::FileIdentity;
        dependency CompileCommand to PrintMarkTool_HelpCommand::HelpCommand;
    }
}
