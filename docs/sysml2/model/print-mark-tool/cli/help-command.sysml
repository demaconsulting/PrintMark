package PrintMarkTool_HelpCommand {
    private import SoftwareItemMetadata::*;

    part def HelpCommand {
        doc /* Built-in help command: answers the help verb from the help cards of the library and the help cards embedded in the tool assembly. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark.Tool/Cli/HelpCommand.cs",
                "src/DemaConsulting.PrintMark.Tool/Help/_source.md",
                "src/DemaConsulting.PrintMark.Tool/Help/getting-started.md",
                "src/DemaConsulting.PrintMark.Tool/Help/command-line.md",
                "src/DemaConsulting.PrintMark.Tool/Help/self-validation.md",
                "src/DemaConsulting.PrintMark.Tool/Help/project.md",
                "src/DemaConsulting.PrintMark.Tool/Help/metadata.md",
                "src/DemaConsulting.PrintMark.Tool/Help/errors.md",
                "src/DemaConsulting.PrintMark.Tool/Help/errors/severity.md",
                "src/DemaConsulting.PrintMark.Tool/Help/files.md",
                "src/DemaConsulting.PrintMark.Tool/Help/theme.md",
                "src/DemaConsulting.PrintMark.Tool/Help/pdfa.md",
                "src/DemaConsulting.PrintMark.Tool/Help/attachments.md");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Cli/HelpCommandTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/help-command.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/help-command.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/help-command.yaml");
        }

        // Serves the help command from the cards of the library and the tool, and reports the tool version
        dependency HelpCommand to OtsDependencies::HelpCards;
        dependency HelpCommand to PrintMarkTool_Program::Program;
        dependency HelpCommand to PrintMarkLibrary_PrintMarkHelp::PrintMarkHelp;
    }
}
